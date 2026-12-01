using System;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SpectralPathTracer
{
    // the Editor's open Game views, which other editor code can't name directly
    public static class GameViews
    {
        #region Private Fields

        // the Game view's class is internal to the Editor, so it can only be found by name
        private static readonly Type GameViewType = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");

        #endregion

        /**
         * <summary>
         * Redraws every open Game view.
         * </summary>
         */
        public static void Repaint()
        {
            if (GameViewType == null)
                return;

            foreach (Object view in Resources.FindObjectsOfTypeAll(GameViewType))
                ((EditorWindow)view).Repaint();
        }
    }
}
