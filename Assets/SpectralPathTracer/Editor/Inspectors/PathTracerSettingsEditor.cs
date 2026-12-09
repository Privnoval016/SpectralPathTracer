using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * The settings Inspector split into foldable sections with a live sample count under Sampling.
     * </summary>
     */
    [CustomEditor(typeof(PathTracerSettings))]
    public class PathTracerSettingsEditor : Editor
    {
        #region Constants

        private const string FoldoutKeyPrefix = "SpectralPathTracer.Settings."; // session state keys for the open sections

        #endregion

        #region Private Fields

        private bool _showLivePaths = true;

        #endregion

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            // the script field stays read only, as the default inspector draws it
            using (new EditorGUI.DisabledScope(true))
                EditorGUILayout.PropertyField(serializedObject.FindProperty("m_Script"));

            if (GUILayout.Button("Restart accumulation"))
                PathTracerOverrides.RequestRestart();

            var settings = (PathTracerSettings)this.target;

            DrawImage(settings);
            DrawSampling(settings);
            DrawSpectral(settings);
            DrawLightTransport(settings);
            DrawDisplay();
            DrawComparison(settings);
            DrawDebug();

            serializedObject.ApplyModifiedProperties();
        }

        public override bool RequiresConstantRepaint()
        {
            return AccumulationProgress.IsAccumulating;
        }

        #region Helpers

        /**
         * <summary>
         * Opens a foldable section whose open state lasts for the Editor session.
         * </summary>
         * <param name="title">The section heading, which also keys its saved state.</param>
         * <returns>True if the section is open and its fields should be drawn.</returns>
         */
        private static bool BeginSection(string title)
        {
            string key = FoldoutKeyPrefix + title;
            bool open = EditorGUILayout.BeginFoldoutHeaderGroup(SessionState.GetBool(key, true), title);
            SessionState.SetBool(key, open);
            return open;
        }

        /**
         * <summary>
         * Draws one serialized field.
         * </summary>
         * <param name="name">The field's name, or the property's name for an auto property.</param>
         */
        private void Field(string name)
        {
            var property = serializedObject.FindProperty(name) ?? serializedObject.FindProperty($"<{name}>k__BackingField");
            EditorGUILayout.PropertyField(property);
        }

        /**
         * <summary>
         * Draws the output size and which modes render.
         * </summary>
         * <param name="settings">The settings being edited.</param>
         */
        private void DrawImage(PathTracerSettings settings)
        {
            if (BeginSection("Image"))
            {
                Field("OutputResolution");
                Field("RenderInEditMode");
                using (new EditorGUI.DisabledScope(!settings.IsEnabledFor(false)))
                    Field("editModeScale");

                Field("RenderInPlayMode");
                using (new EditorGUI.DisabledScope(!settings.IsEnabledFor(true)))
                    Field("playModeScale");
            }
            EditorGUILayout.EndFoldoutHeaderGroup();
        }

        /**
         * <summary>
         * Draws how long and how deep to sample, with the live sample readouts under it.
         * </summary>
         * <param name="settings">The settings being edited.</param>
         */
        private void DrawSampling(PathTracerSettings settings)
        {
            if (BeginSection("Sampling"))
            {
                Field("TargetSamples");
                Field("FrameBudgetMs");
                Field("PixelJitter");
                Field("RussianRoulette");
                Field("MaxBounces");

                string target = AccumulationProgress.TargetSamples == 0 ? "no limit" : AccumulationProgress.TargetSamples.ToString();
                EditorGUILayout.LabelField("Samples", $"{AccumulationProgress.Samples} / {target}");
                EditorGUILayout.LabelField("Frame", $"{RenderStats.FrameMs:F1} ms, {RenderStats.WavesPerFrame} waves");

                // split screen runs every wave twice so the counts cover both images
                string heading = settings.SplitScreen ? "Live paths per depth (both images)" : "Live paths per depth";
                _showLivePaths = EditorGUILayout.Foldout(_showLivePaths, heading, true);
                if (_showLivePaths)
                    DrawLivePaths(settings.MaxBounces);
            }
            EditorGUILayout.EndFoldoutHeaderGroup();
        }

        /**
         * <summary>
         * Draws the spectral switch and the wavelength settings that only matter while a spectral image is drawn.
         * </summary>
         * <param name="settings">The settings being edited.</param>
         */
        private void DrawSpectral(PathTracerSettings settings)
        {
            if (BeginSection("Spectral"))
            {
                // split screen renders both modes so the single-mode switch does nothing
                using (new EditorGUI.DisabledScope(settings.SplitScreen))
                    Field("Spectral");

                // the lock only affects spectral paths so it waits for a spectral image
                bool drawsSpectral = settings.Spectral || settings.SplitScreen;
                using (new EditorGUI.DisabledScope(!drawsSpectral))
                {
                    // RGB mode never turns a color into a spectrum
                    Field("Upsampling");
                    Field("LockWavelength");

                    using (new EditorGUI.DisabledScope(!settings.LockWavelength))
                        Field("LockedWavelength");

                    // a locked wavelength never draws from the distribution
                    using (new EditorGUI.DisabledScope(settings.LockWavelength))
                    {
                        Field("LightShare");
                        Field("StratifyWavelengths");
                    }
                }
            }
            EditorGUILayout.EndFoldoutHeaderGroup();
        }

        /**
         * <summary>
         * Draws the strategy, how lights are picked, and the single strategy view.
         * </summary>
         * <param name="settings">The settings being edited.</param>
         */
        private void DrawLightTransport(PathTracerSettings settings)
        {
            if (BeginSection("Light Transport"))
            {
                Field("Strategy");
                Field("LightSelection");

                // path tracing has no light paths and MIS ties them to Max Bounces
                bool mis = settings.Strategy == Strategy.Mis;
                using (new EditorGUI.DisabledScope(settings.Strategy == Strategy.PathTracing || mis))
                    Field("MaxLightVertices");

                // only MIS runs every strategy so only it can show one
                using (new EditorGUI.DisabledScope(!mis))
                    Field("ShowOneStrategy");

                using (new EditorGUI.DisabledScope(!mis || !settings.ShowOneStrategy))
                {
                    Field("ViewLightVertices");
                    Field("ViewCameraVertices");
                    Field("ViewWeighted");
                }
            }
            EditorGUILayout.EndFoldoutHeaderGroup();
        }

        /**
         * <summary>
         * Draws how the radiance becomes the picture.
         * </summary>
         */
        private void DrawDisplay()
        {
            if (BeginSection("Display"))
            {
                Field("Exposure");
                Field("ToneMapping");
                Field("GamutMapping");
            }
            EditorGUILayout.EndFoldoutHeaderGroup();
        }

        /**
         * <summary>
         * Draws the RGB against spectral split screen.
         * </summary>
         * <param name="settings">The settings being edited.</param>
         */
        private void DrawComparison(PathTracerSettings settings)
        {
            if (BeginSection("Comparison"))
            {
                Field("SplitScreen");
                using (new EditorGUI.DisabledScope(!settings.SplitScreen))
                {
                    Field("SplitAxis");
                    Field("SplitPosition");
                }
            }
            EditorGUILayout.EndFoldoutHeaderGroup();
        }

        /**
         * <summary>
         * Draws the pause switch and the checks that replace the image.
         * </summary>
         */
        private void DrawDebug()
        {
            if (BeginSection("Debug"))
            {
                Field("Paused");
                Field("ShowGrayRamp");
                Field("ShowSpectrumStrip");
            }
            EditorGUILayout.EndFoldoutHeaderGroup();
        }

        /**
         * <summary>
         * Lists each depth's live path count and its share of the paths that started.
         * </summary>
         * <param name="maxBounces">The deepest depth to list.</param>
         */
        private static void DrawLivePaths(int maxBounces)
        {
            IReadOnlyList<uint> livePaths = RenderStats.LivePaths;
            float started = livePaths[0];

            EditorGUI.indentLevel++;
            for (int depth = 0; depth <= maxBounces && depth < livePaths.Count; depth++)
            {
                float share = started > 0f ? livePaths[depth] / started : 0f;
                EditorGUILayout.LabelField($"Depth {depth}", $"{livePaths[depth]:N0}  ({share:P1})");
            }
            EditorGUI.indentLevel--;
        }

        #endregion
    }
}