using System;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEditor.Presets;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * Renders a RenderQueue's jobs one after another: each job copies its preset over the live settings, opens its scene,
     * renders in Play Mode, saves to Recordings/Presentation and leaves Play Mode for the next. The live settings come back
     * at the end.
     * </summary>
     */
    [InitializeOnLoad]
    public static class RenderQueueRunner
    {
        #region Constants

        private const string OutputFolder = "Recordings/Presentation";
        private const string LogPath = "Recordings/RenderQueue.log";
        private const float StillBudgetMs = 250f; // big frames converge faster, nobody's watching

        // entering Play Mode reloads every script so all the state lives in SessionState
        private const string QueueKey = "SpectralPathTracer.RenderQueue.Queue";
        private const string IndexKey = "SpectralPathTracer.RenderQueue.Index";
        private const string PhaseKey = "SpectralPathTracer.RenderQueue.Phase";
        private const string BackupKey = "SpectralPathTracer.RenderQueue.Backup";
        private const string StartKey = "SpectralPathTracer.RenderQueue.Start";
        private const string ReportKey = "SpectralPathTracer.RenderQueue.Report";
        private const string FramesKey = "SpectralPathTracer.RenderQueue.Frames";
        private const string RateKey = "SpectralPathTracer.RenderQueue.Rate";
        private const string AwakeKey = "SpectralPathTracer.RenderQueue.Awake";

        #endregion

        #region Private Fields

        private static bool _capturing; // a still's readback is in flight, only ever inside one Play Mode session

        #endregion

        private enum Phase
        {
            Idle,
            Load, // edit mode, open the next job's scene
            Start, // waiting for Play Mode, then start the job
            Render, // waiting for the job to finish
            Finish // done, leave Play Mode
        }

        #region Properties

        public static bool IsRunning => CurrentPhase != Phase.Idle;

        public static string Status
        {
            get
            {
                RenderQueue queue = Queue;
                int index = SessionState.GetInt(IndexKey, 0);
                if (queue == null || index >= queue.Jobs.Count)
                    return "Finishing";


                return $"Job {index + 1} of {queue.Jobs.Count}: {queue.Jobs[index].Name}, {AccumulationProgress.Samples} samples";
            }
        }

        private static Phase CurrentPhase
        {
            get => (Phase)SessionState.GetInt(PhaseKey, (int)Phase.Idle);
            set => SessionState.SetInt(PhaseKey, (int)value);
        }

        private static RenderQueue Queue => AssetDatabase.LoadAssetAtPath<RenderQueue>(SessionState.GetString(QueueKey, ""));

        private static RenderJob CurrentJob
        {
            get
            {
                RenderQueue queue = Queue;
                int index = SessionState.GetInt(IndexKey, 0);
                return queue != null && index < queue.Jobs.Count ? queue.Jobs[index] : null;
            }
        }

        private static double Elapsed => EditorApplication.timeSinceStartup - SessionState.GetFloat(StartKey, 0f);

        #endregion

        static RenderQueueRunner()
        {
            EditorApplication.update += Tick;
        }

        /**
         * <summary>
         * Starts rendering a queue from its first job.
         * </summary>
         * <param name="queue">The queue to render.</param>
         */
        public static void Run(RenderQueue queue)
        {
            // opening the first scene would throw away unsaved work without asking
            if (EditorApplication.isPlaying || SceneManager.GetActiveScene().isDirty)
            {
                EditorUtility.DisplayDialog("Render Queue", "Leave Play Mode and save the open scene first.", "OK");
                return;
            }

            PathTracerSettings live = FurnaceCheck.LoadSettings();
            SessionState.SetString(BackupKey, EditorJsonUtility.ToJson(live));
            SessionState.SetString(QueueKey, AssetDatabase.GetAssetPath(queue));
            SessionState.SetInt(IndexKey, 0);
            KeepAwake();

            Directory.CreateDirectory(OutputFolder);
            Log($"Queue {queue.name} started, {queue.Jobs.Count} jobs");
            CurrentPhase = Phase.Load;
        }

        /**
         * <summary>
         * Stops the queue after the current job and puts the live settings back.
         * </summary>
         * <param name="reason">Why, for the log.</param>
         */
        public static void Stop(string reason)
        {
            Log($"Queue stopped: {reason}");
            CurrentPhase = Phase.Idle;
            PathTracerOverrides.Clear();
            RestoreSettings();
            LetSleep();
            if (EditorApplication.isPlaying)
                EditorApplication.ExitPlaymode();
        }

        private static void Tick()
        {
            switch (CurrentPhase)
            {
                case Phase.Load:
                    Load();
                    break;
                case Phase.Start:
                    if (EditorApplication.isPlaying)
                        StartJob();
                    break;
                case Phase.Render:
                    CheckJob();
                    break;
                case Phase.Finish:
                    FinishJob();
                    break;
            }
        }

        #region Helpers

        private static void Load()
        {
            // the last job's Play Mode has to end before a scene can open
            if (EditorApplication.isPlaying)
            {
                EditorApplication.ExitPlaymode();
                return;
            }
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;

            RenderQueue queue = Queue;
            int index = SessionState.GetInt(IndexKey, 0);
            // a job whose output is already there was done by an earlier run, so Run again picks up where a stop left off
            while (queue != null && index < queue.Jobs.Count && (!queue.Jobs[index].Enabled || queue.Jobs[index].Scene == null || Done(queue.Jobs[index])))
                index++;
            SessionState.SetInt(IndexKey, index);

            if (queue == null || index >= queue.Jobs.Count)
            {
                Log("Queue done");
                CurrentPhase = Phase.Idle;
                RestoreSettings();
                LetSleep();
                return;
            }

            RenderJob job = queue.Jobs[index];
            EditorSceneManager.OpenScene(AssetDatabase.GetAssetPath(job.Scene));
            ApplyPreset(job.Preset);

            CurrentPhase = Phase.Start;
            EditorApplication.EnterPlaymode();
        }

        private static void StartJob()
        {
            RenderJob job = CurrentJob;
            Application.runInBackground = true;
            SessionState.SetFloat(StartKey, (float)EditorApplication.timeSinceStartup);
            SessionState.SetString(FramesKey, "");
            _capturing = false;

            bool started = job.Kind switch
            {
                RenderJobKind.Movie => StartMovie(job),
                RenderJobKind.Wipe => StartWipe(job),
                _ => StartStill(job)
            };

            if (!started)
            {
                Log($"{job.Name}: couldn't start, skipped");
                CurrentPhase = Phase.Finish;
                return;
            }


            Log($"{job.Name}: started ({job.Kind}, {job.Samples} samples)");
            CurrentPhase = Phase.Render;
        }

        private static bool StartStill(RenderJob job)
        {
            PathTracerOverrides.TargetSamples = job.Samples;
            PathTracerOverrides.FrameBudgetMs = StillBudgetMs;
            PathTracerOverrides.RequestRestart();
            SessionState.SetInt(ReportKey, AccumulationProgress.Reports);
            return true;
        }

        private static bool StartMovie(RenderJob job)
        {
            var movie = UnityEngine.Object.FindAnyObjectByType<MovieMode>(FindObjectsInactive.Include);
            if (movie == null || movie.Director == null)
                return false;

            // Play Mode changes vanish on exit so the scene's own sample count is safe
            var serialized = new SerializedObject(movie);
            serialized.FindProperty("<SamplesPerFrame>k__BackingField").intValue = job.Samples;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            SessionState.SetString(FramesKey, Path.Combine(movie.OutputFolder, movie.Director.playableAsset.name));
            SessionState.SetInt(RateKey, movie.FrameRate);
            movie.enabled = true;
            movie.gameObject.SetActive(true);
            return true;
        }

        private static bool StartWipe(RenderJob job)
        {
            PathTracerSettings live = FurnaceCheck.LoadSettings();
            if (!live.SplitScreen)
                return false;

            // the wipe converges once before it moves, and at 33 ms a cheap scene never got there overnight
            PathTracerOverrides.FrameBudgetMs = StillBudgetMs;

            var holder = new GameObject("Render Queue Wipe");
            holder.SetActive(false);
            var wipe = holder.AddComponent<SplitWipe>();
            var serialized = new SerializedObject(wipe);
            serialized.FindProperty("<Settings>k__BackingField").objectReferenceValue = live;
            serialized.FindProperty("<Samples>k__BackingField").intValue = job.Samples;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            SessionState.SetString(FramesKey, Path.Combine(wipe.OutputFolder, SceneManager.GetActiveScene().name + "Wipe"));
            SessionState.SetInt(RateKey, wipe.FrameRate);
            holder.SetActive(true);
            return true;
        }

        private static void CheckJob()
        {
            RenderJob job = CurrentJob;

            // Play Mode ended under us, by hand or a crash in a script
            if (!EditorApplication.isPlaying)
            {
                Stop($"{job?.Name}: Play Mode ended before the job finished");
                return;
            }
            if (Elapsed > job.TimeoutMinutes * 60f)
            {
                Log($"{job.Name}: timed out after {job.TimeoutMinutes} minutes");
                SessionState.SetString(FramesKey, ""); // half a movie would count as done on the next run
                CurrentPhase = Phase.Finish;
                return;
            }

            bool done = job.Kind switch
            {
                RenderJobKind.Movie => !UnityEngine.Object.FindAnyObjectByType<MovieMode>(FindObjectsInactive.Include).enabled,
                RenderJobKind.Wipe => !UnityEngine.Object.FindAnyObjectByType<SplitWipe>(FindObjectsInactive.Include).enabled,
                _ => StillDone(job)
            };
            if (done)
                CurrentPhase = Phase.Finish;
        }

        private static bool StillDone(RenderJob job)
        {
            // a report from before the restart still has the last scene's count
            if (_capturing || AccumulationProgress.Reports == SessionState.GetInt(ReportKey, 0) || AccumulationProgress.Samples < job.Samples)
                return false;

            _capturing = true;
            string path = Path.Combine(OutputFolder, job.Name + ".png");
            DisplayCapture.Request((pixels, size) =>
            {
                byte[] png = ImageConversion.EncodeArrayToPNG(pixels, GraphicsFormat.R8G8B8A8_SRGB, (uint)size.x, (uint)size.y);
                File.WriteAllBytes(path, png);
                CurrentPhase = Phase.Finish;
            });
            return false; // the callback finishes it
        }

        private static void FinishJob()
        {
            RenderJob job = CurrentJob;
            Log($"{job.Name}: finished in {Elapsed / 60.0:F1} min");

            string frames = SessionState.GetString(FramesKey, "");
            if (frames.Length > 0)
                Encode(frames, SessionState.GetInt(RateKey, 30), Path.Combine(OutputFolder, job.Name + ".mp4"));

            PathTracerOverrides.Clear();
            SessionState.SetInt(IndexKey, SessionState.GetInt(IndexKey, 0) + 1);
            CurrentPhase = Phase.Load;
        }

        private static bool Done(RenderJob job)
        {
            string extension = job.Kind == RenderJobKind.Still ? ".png" : ".mp4";
            return File.Exists(Path.Combine(OutputFolder, job.Name + extension));
        }

        private static void ApplyPreset(Preset preset)
        {
            if (preset == null)
                return;

            // a preset made from the settings asset carries its name, which would stop matching the file if it changed
            PathTracerSettings live = FurnaceCheck.LoadSettings();
            string name = live.name;
            preset.ApplyTo(live);
            live.name = name;
            EditorUtility.SetDirty(live);
            AssetDatabase.SaveAssetIfDirty(live);
        }

        private static void RestoreSettings()
        {
            string backup = SessionState.GetString(BackupKey, "");
            if (backup.Length == 0)
                return;

            PathTracerSettings live = FurnaceCheck.LoadSettings();
            string name = live.name;
            EditorJsonUtility.FromJsonOverwrite(backup, live);
            live.name = name;
            EditorUtility.SetDirty(live);
            AssetDatabase.SaveAssetIfDirty(live);
            SessionState.EraseString(BackupKey);
        }

        /**
         * <summary>
         * Turns a folder of frame_0000.png frames into an H.264 movie with ffmpeg, in the background.
         * </summary>
         * <param name="frames">The folder of frames.</param>
         * <param name="frameRate">Frames per second.</param>
         * <param name="output">The .mp4 to write.</param>
         */
        private static void Encode(string frames, int frameRate, string output)
        {
            string ffmpeg = new[] { "/opt/homebrew/bin/ffmpeg", "/usr/local/bin/ffmpeg" }.FirstOrNull(File.Exists);
            if (ffmpeg == null)
            {
                Log($"no ffmpeg, frames left in {frames}");
                return;
            }

            // yuv420p since Slides and QuickTime won't play anything else, crf 16 is close to lossless
            var start = new ProcessStartInfo(ffmpeg,
                $"-loglevel error -y -framerate {frameRate} -i \"{frames}/frame_%04d.png\" -c:v libx264 -pix_fmt yuv420p -crf 16 \"{output}\"")
            {
                UseShellExecute = false,
                CreateNoWindow = true
            };
            Process.Start(start);
            Log($"encoding {output}");
        }

        // the queue runs overnight and a sleeping Mac renders nothing
        private static void KeepAwake()
        {
            if (Application.platform != RuntimePlatform.OSXEditor)
                return;

            Process caffeinate = Process.Start(new ProcessStartInfo("/usr/bin/caffeinate", "-di") { UseShellExecute = false, CreateNoWindow = true });
            SessionState.SetInt(AwakeKey, caffeinate?.Id ?? 0);
        }

        private static void LetSleep()
        {
            int id = SessionState.GetInt(AwakeKey, 0);
            SessionState.EraseInt(AwakeKey);
            if (id == 0)
                return;

            try
            {
                Process.GetProcessById(id).Kill();
            }
            catch (ArgumentException)
            {
                // already gone
            }
        }

        private static void Log(string line)
        {
            string stamped = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {line}";
            Debug.Log($"Render queue: {line}");
            Directory.CreateDirectory(Path.GetDirectoryName(LogPath));
            File.AppendAllText(LogPath, stamped + Environment.NewLine);
        }

        private static string FirstOrNull(this string[] paths, Func<string, bool> test)
        {
            foreach (string path in paths)
                if (test(path))
                    return path;


            return null;
        }

        #endregion
    }
}
