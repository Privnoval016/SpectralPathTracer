using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Presets;
using UnityEngine;

namespace SpectralPathTracer
{
    public enum RenderJobKind
    {
        Still, // one image at Samples
        Movie, // the scene's Movie Mode object, at Samples per frame
        Wipe // a SplitWipe from RGB to spectral, converged to Samples
    }

    /**
     * <summary>
     * One shot in a render queue: a scene, the settings to render it with, and what to save.
     * </summary>
     */
    [Serializable]
    public class RenderJob
    {
        [field: Tooltip("Off skips the job.")]
        [field: SerializeField] public bool Enabled { get; private set; } = true;

        [field: Tooltip("The output's file name in Recordings/Presentation, without an extension.")]
        [field: SerializeField] public string Name { get; private set; } = "shot";

        [field: SerializeField] public SceneAsset Scene { get; private set; }

        [field: Tooltip("A PathTracerSettings preset applied to the live settings for this job; empty keeps the live ones.")]
        [field: SerializeField] public Preset Preset { get; private set; }

        [field: SerializeField] public RenderJobKind Kind { get; private set; } = RenderJobKind.Still;

        [field: Tooltip("Samples per pixel for a still or a wipe, or per frame for a movie.")]
        [field: Min(1)]
        [field: SerializeField] public int Samples { get; private set; } = 4096;

        [field: Tooltip("Gives up on the job after this many minutes, so one hang can't eat the night.")]
        [field: Min(1f)]
        [field: SerializeField] public float TimeoutMinutes { get; private set; } = 600f;
    }

    /**
     * <summary>
     * A list of shots for RenderQueueRunner to render one after another, unattended.
     * </summary>
     */
    [CreateAssetMenu(fileName = "RenderQueue", menuName = "Spectral Path Tracer/Render Queue")]
    public class RenderQueue : ScriptableObject
    {
        [field: SerializeField] public List<RenderJob> Jobs { get; private set; } = new List<RenderJob>();
    }

    [CustomEditor(typeof(RenderQueue))]
    public class RenderQueueEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            EditorGUILayout.Space();

            if (RenderQueueRunner.IsRunning)
            {
                EditorGUILayout.HelpBox(RenderQueueRunner.Status, MessageType.Info);
                if (GUILayout.Button("Stop"))
                    RenderQueueRunner.Stop("stopped by hand");
                return;
            }


            if (GUILayout.Button("Run"))
                RenderQueueRunner.Run((RenderQueue)target);
        }
    }
}
