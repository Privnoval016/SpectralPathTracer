using UnityEditor;

namespace SpectralPathTracer
{
    // redraws the Scene view when the path inspector gets new paths, since gizmos only update on a repaint
    [InitializeOnLoad]
    public static class PathInspectorRepaint
    {
        #region Private Fields

        private static int _drawnVersion;

        #endregion

        static PathInspectorRepaint()
        {
            EditorApplication.update += OnUpdate;
        }

        private static void OnUpdate()
        {
            if (PathProbe.Version == _drawnVersion)
                return;

            _drawnVersion = PathProbe.Version;
            SceneView.RepaintAll();
        }
    }
}
