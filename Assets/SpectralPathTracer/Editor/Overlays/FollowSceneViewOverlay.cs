using UnityEditor;
using UnityEditor.Overlays;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * Scene view overlay that makes the Main Camera follow the Scene view in Edit Mode so shots are framed with the
     * Scene view's own navigation.
     * </summary>
     */
    [Overlay(typeof(SceneView), OverlayId, "Follow Scene View", false)]
    public class FollowSceneViewOverlay : Overlay
    {
        #region Private Fields

        private const string OverlayId = "spectral-path-tracer-follow-scene-view";

        #endregion

        public override void OnCreated()
        {
            SceneView.duringSceneGui += OnSceneGui;
        }

        public override void OnWillBeDestroyed()
        {
            SceneView.duringSceneGui -= OnSceneGui;
        }

        public override VisualElement CreatePanelContent()
        {
            var toggle = new Toggle("Main Camera follows") { value = FollowSceneViewSettings.instance.Follow };
            toggle.RegisterValueChangedCallback(e =>
            {
                FollowSceneViewSettings.instance.Follow = e.newValue;
                FollowSceneViewSettings.instance.SaveSettings();
            });
            return toggle;
        }

        #region Helpers

        private void OnSceneGui(SceneView sceneView)
        {
            // every Scene view gets its own overlay instance, so only ours moves the camera and only while it's showing,
            // otherwise a hidden overlay with Follow saved on would keep moving the camera with nothing on screen saying why
            if (!displayed || sceneView != containerWindow)
                return;

            Camera gameCamera = Camera.main;
            if (!FollowSceneViewSettings.instance.Follow || Application.isPlaying || gameCamera == null)
                return;

            Transform view = sceneView.camera.transform;
            if (gameCamera.transform.position == view.position && gameCamera.transform.rotation == view.rotation && gameCamera.fieldOfView == sceneView.camera.fieldOfView)
                return;

            // only writes when something changed so a still Scene view doesn't restart accumulation every repaint
            gameCamera.transform.SetPositionAndRotation(view.position, view.rotation);
            gameCamera.fieldOfView = sceneView.camera.fieldOfView;

            // a script move isn't a scene edit to unity, so without this the new framing could close unsaved
            EditorSceneManager.MarkSceneDirty(gameCamera.gameObject.scene);
        }

        #endregion
    }
}