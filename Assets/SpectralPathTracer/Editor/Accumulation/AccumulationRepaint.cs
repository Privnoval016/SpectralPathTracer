using UnityEditor;
using UnityEngine;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * Repaints the Game view in Edit Mode while samples are still accumulating.
     * </summary>
     */
    [InitializeOnLoad]
    public static class AccumulationRepaint
    {
        static AccumulationRepaint()
        {
            EditorApplication.update += OnUpdate;
        }

        private static void OnUpdate()
        {
            // Play Mode renders every frame on its own
            if (Application.isPlaying || !AccumulationProgress.IsAccumulating)
                return;

            // QueuePlayerLoopUpdate doesn't redraw the Game view
            GameViews.Repaint();
        }
    }
}