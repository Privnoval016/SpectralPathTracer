using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace SpectralPathTracer
{
    // draws a spectrum as a curve over 360 to 830 nm above each wavelength's hue, with the color it shows on screen
    public static class SpectrumPreview
    {
        #region Constants

        private const string SigmoidTablePath = "Assets/SpectralPathTracer/Data/SigmoidTable.bytes";

        private const float PlotHeight = 90f; // pixels
        private const float SwatchWidth = 40f; // pixels beside the plot
        private const float Gap = 6f; // pixels between the plot and the swatch
        private const int HueStep = 5; // nm per column of the hue strip
        private const float HueDimming = 0.35f; // keeps the strip dark enough for the curve to read on top

        #endregion

        private static SigmoidTable _sigmoidTable;

        #region Properties

        /**
         * <summary>
         * The renderer's table that fits a color to a sigmoid spectrum, loaded on first use.
         * </summary>
         */
        public static SigmoidTable SigmoidTable
        {
            get
            {
                if (_sigmoidTable == null)
                {
                    var bytes = AssetDatabase.LoadAssetAtPath<TextAsset>(SigmoidTablePath);
                    if (bytes != null)
                        _sigmoidTable = SigmoidTable.Read(bytes.bytes);
                }

                return _sigmoidTable;
            }
        }

        #endregion

        /**
         * <summary>
         * Draws a labeled spectrum preview with the color the spectrum shows on screen.
         * </summary>
         * <param name="label">The heading above the plot.</param>
         * <param name="spectrum">The spectrum's value at a wavelength in nm.</param>
         * <param name="color">The linear sRGB color the spectrum shows.</param>
         * <param name="top">The value at the top of the plot, or 0 to fit the curve's peak.</param>
         * <param name="peaks">Wavelengths the curve must pass through such as narrow line centers, or null.</param>
         */
        public static void Draw(string label, Func<float, float> spectrum, Vector3 color, float top = 0f, IEnumerable<float> peaks = null)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField(label, EditorStyles.boldLabel);

            Rect row = GUILayoutUtility.GetRect(0f, PlotHeight, GUILayout.ExpandWidth(true));
            var plot = new Rect(row.x, row.y, row.width - SwatchWidth - Gap, row.height);
            var swatch = new Rect(plot.xMax + Gap, row.y, SwatchWidth, row.height);

            // layout passes only reserve the space
            if (Event.current.type != EventType.Repaint)
                return;

            DrawHues(plot);
            DrawCurve(plot, spectrum, top, peaks);
            EditorGUI.DrawRect(swatch, OnScreen(color));
        }

        #region Helpers

        private static void DrawHues(Rect plot)
        {
            float span = Cie.LastWavelength - Cie.FirstWavelength;
            for (int lambda = Cie.FirstWavelength; lambda < Cie.LastWavelength; lambda += HueStep)
            {
                float x = plot.x + (lambda - Cie.FirstWavelength) / span * plot.width;
                float width = HueStep / span * plot.width + 1f; // one pixel of overlap hides the seams
                EditorGUI.DrawRect(new Rect(x, plot.y, width, plot.height), OnScreen(Hue(lambda + 0.5f * HueStep) * HueDimming));
            }

            // the visible range's landmarks along the bottom
            foreach (int lambda in new[] { 400, 500, 600, 700 })
            {
                float x = plot.x + (lambda - Cie.FirstWavelength) / span * plot.width;
                GUI.Label(new Rect(x - 12f, plot.yMax - 14f, 30f, 14f), lambda.ToString(), EditorStyles.miniLabel);
            }
        }

        private static void DrawCurve(Rect plot, Func<float, float> spectrum, float top, IEnumerable<float> peaks)
        {
            // one sample per pixel column, plus any narrow peaks a column could step over
            var wavelengths = new List<float>();
            int columns = Mathf.Max(2, (int)plot.width);
            for (int i = 0; i < columns; i++)
                wavelengths.Add(Mathf.Lerp(Cie.FirstWavelength, Cie.LastWavelength, i / (columns - 1f)));

            if (peaks != null)
                wavelengths.AddRange(peaks);

            wavelengths.Sort();

            var values = new float[wavelengths.Count];
            float peak = 0f;
            for (int i = 0; i < values.Length; i++)
            {
                values[i] = spectrum(wavelengths[i]);
                peak = Mathf.Max(peak, values[i]);
            }

            float scale = top > 0f ? top : peak;
            if (scale <= 0f)
                return;

            float span = Cie.LastWavelength - Cie.FirstWavelength;
            var points = new Vector3[values.Length];
            for (int i = 0; i < points.Length; i++)
            {
                float x = plot.x + (wavelengths[i] - Cie.FirstWavelength) / span * plot.width;
                float y = plot.yMax - Mathf.Clamp01(values[i] / scale) * (plot.height - 4f) - 2f;
                points[i] = new Vector3(x, y, 0f);
            }

            Handles.color = Color.white;
            Handles.DrawAAPolyLine(2f, points);
            GUI.Label(new Rect(plot.x + 4f, plot.y + 2f, 120f, 14f), $"top {scale:G3}", EditorStyles.miniLabel);
        }

        // one wavelength's color with white added until it fits in sRGB and its brightest channel at 1
        private static Vector3 Hue(float lambda)
        {
            Vector3 rgb = Cie.XyzToLinearSrgb(Cie.MatchingFunctions(lambda));
            rgb -= Vector3.one * Mathf.Min(0f, Mathf.Min(rgb.x, Mathf.Min(rgb.y, rgb.z)));
            float brightest = Mathf.Max(rgb.x, Mathf.Max(rgb.y, rgb.z));


            return brightest > 0f ? rgb / brightest : Vector3.zero;
        }

        // the inspector draws in gamma space, so a linear color is clipped into range and encoded first
        private static Color OnScreen(Vector3 linear)
        {
            linear = Vector3.Max(linear, Vector3.zero);
            float brightest = Mathf.Max(linear.x, Mathf.Max(linear.y, linear.z));
            if (brightest > 1f)
                linear /= brightest;


            return new Color(linear.x, linear.y, linear.z).gamma;
        }

        #endregion
    }
}
