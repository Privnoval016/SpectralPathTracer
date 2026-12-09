using System.IO;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.SceneManagement;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * Records a wipe from the RGB image to the spectral one. Split screen keeps both images accumulating, so the scene converges
     * once and then only the divider moves, one saved frame at a time.
     * </summary>
     */
    [DisallowMultipleComponent]
    public class SplitWipe : MonoBehaviour
    {
        #region Private Fields

        private int _frame;
        private int _startReport;

        private bool _wasRunInBackground;
        private bool _capturing;
        private string _folder;

        #endregion

        #region Inspector Fields

        [field: Tooltip("The settings, which must have Split Screen on.")]
        [field: SerializeField] public PathTracerSettings Settings { get; private set; }

        [field: Tooltip("Samples per pixel before the wipe starts; both images converge together.")]
        [field: Min(1)]
        [field: SerializeField] public int Samples { get; private set; } = 4096;

        [field: Tooltip("Movie frames per second.")]
        [field: Min(1)]
        [field: SerializeField] public int FrameRate { get; private set; } = 30;

        [field: Tooltip("Seconds the image holds still before and after the wipe.")]
        [field: Min(0f)]
        [field: SerializeField] public float HoldSeconds { get; private set; } = 1f;

        [field: Tooltip("Seconds the divider takes to cross the screen.")]
        [field: Min(0.1f)]
        [field: SerializeField] public float WipeSeconds { get; private set; } = 2f;

        [field: Tooltip("Divider position at the start; 1 shows only RGB, 0 only spectral.")]
        [field: Range(0f, 1f)]
        [field: SerializeField] public float From { get; private set; } = 1f;

        [field: Tooltip("Divider position at the end.")]
        [field: Range(0f, 1f)]
        [field: SerializeField] public float To { get; private set; } = 0f;

        [field: Tooltip("Folder for the frames, relative to the project root; each scene gets its own subfolder.")]
        [field: SerializeField] public string OutputFolder { get; private set; } = "Recordings";

        #endregion

        #region Properties

        private int HoldFrames => Mathf.RoundToInt(HoldSeconds * FrameRate);
        private int WipeFrames => Mathf.Max(1, Mathf.RoundToInt(WipeSeconds * FrameRate));
        public int FrameCount => 2 * HoldFrames + WipeFrames + 1;

        #endregion

        private void OnEnable()
        {
            // nothing to wipe between without both images
            if (!Settings || !Settings.SplitScreen)
            {
                Debug.LogWarning("Split Wipe needs its settings with Split Screen on");
                enabled = false;
                return;
            }

            _wasRunInBackground = Application.runInBackground;
            Application.runInBackground = true;

            _frame = 0;
            _capturing = false;
            _folder = Path.Combine(OutputFolder, SceneManager.GetActiveScene().name + "Wipe");
            Directory.CreateDirectory(_folder);

            PathTracerOverrides.TargetSamples = Samples;
            PathTracerOverrides.SplitPosition = PositionAt(0);
            PathTracerOverrides.RequestRestart();
            _startReport = AccumulationProgress.Reports;
        }

        private void OnDisable()
        {
            Application.runInBackground = _wasRunInBackground;
            PathTracerOverrides.TargetSamples = null;
            PathTracerOverrides.SplitPosition = null;
        }

        private void Update()
        {
            // a report from before the restart still has the old sample count
            if (_capturing || AccumulationProgress.Reports == _startReport || AccumulationProgress.Samples < Samples)
                return;

            // the divider only changes what Display picks so this frame already shows it
            PathTracerOverrides.SplitPosition = PositionAt(_frame);
            _capturing = true;
            DisplayCapture.Request(OnCaptured);
        }

        /**
         * <summary>
         * Saves a wipe frame and moves on to the next one.
         * </summary>
         * <param name="pixels">The frame's sRGB pixels, bottom row first.</param>
         * <param name="size">The frame's size in pixels.</param>
         */
        private void OnCaptured(Color32[] pixels, Vector2Int size)
        {
            // a capture can still land after the wipe was stopped
            if (!enabled)
                return;

            byte[] png = ImageConversion.EncodeArrayToPNG(pixels, GraphicsFormat.R8G8B8A8_SRGB, (uint)size.x, (uint)size.y);
            File.WriteAllBytes(Path.Combine(_folder, $"frame_{_frame:D4}.png"), png);

            _capturing = false;
            _frame++;
            if (_frame < FrameCount)
                return;

            Debug.Log($"Split wipe saved {FrameCount} frames to {_folder}");
            enabled = false;
        }

        /**
         * <summary>
         * The divider position for a movie frame: held, then eased across, then held again.
         * </summary>
         * <param name="frame">The movie frame.</param>
         * <returns>The split position, 0 to 1.</returns>
         */
        private float PositionAt(int frame)
        {
            float t = Mathf.Clamp01((frame - HoldFrames) / (float)WipeFrames);
            return Mathf.Lerp(From, To, Mathf.SmoothStep(0f, 1f, t)); // eased so it doesn't jerk at the ends
        }
    }
}
