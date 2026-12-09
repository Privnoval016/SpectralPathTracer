using UnityEngine;
using UnityEngine.InputSystem;

namespace SpectralPathTracer
{
    // draws the last paths behind one pixel in the Scene view and its wavelengths and spectrum in the Game view
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public class PathInspector : MonoBehaviour
    {
        #region Constants

        private const float ReferenceHeight = 1080f; // the panel is laid out for a 1080 pixel tall screen and scaled to fit
        private const float PanelWidth = 380f; // in reference pixels
        private const float PanelHeight = 220f;
        private const float PlotHeight = 110f; // the spectrum's tallest bar
        private const float Margin = 16f;
        private const float OlderAlpha = 0.3f; // how faint every path but the newest is drawn

        #endregion

        #region Private Fields

        private GUIStyle _labelStyle;

        #endregion

        #region Inspector Fields

        [field: Tooltip("The settings whose render and output sizes map the cursor onto a pixel.")]
        [field: SerializeField] public PathTracerSettings Settings { get; private set; }

        [field: Tooltip("The render pixel to inspect, counted from the bottom left.")]
        [field: SerializeField] public Vector2Int Pixel { get; private set; } = new Vector2Int(480, 270);

        [field: Tooltip("Probes the pixel under the cursor in Play Mode.")]
        [field: SerializeField] public InputAction Pick { get; private set; } = new InputAction("Pick", InputActionType.Button, "<Keyboard>/p");

        [field: Tooltip("Where the pointer is, in screen pixels.")]
        [field: SerializeField] public InputAction Point { get; private set; } = new InputAction("Point", InputActionType.Value, "<Pointer>/position");

        [field: Tooltip("Show the wavelengths and spectrum panel in the Game view.")]
        [field: SerializeField] public bool ShowPanel { get; private set; } = true;

        [field: Tooltip("How far a ray that leaves the scene is drawn, in meters.")]
        [field: Min(0f)]
        [field: SerializeField] public float EscapeLength { get; private set; } = 0.3f;

        #endregion

        private void OnEnable()
        {
            Pick.Enable();
            Point.Enable();
            PathProbe.Pixel = Pixel;
        }

        private void OnDisable()
        {
            Pick.Disable();
            Point.Disable();
            PathProbe.Pixel = null; // the renderer stops recording once nobody watches
        }

        private void OnValidate()
        {
            if (isActiveAndEnabled)
                PathProbe.Pixel = Pixel;
        }

        private void Update()
        {
            if (!Application.isPlaying || Settings == null || !Pick.WasPressedThisFrame())
                return;

            if (TryPixelAt(Point.ReadValue<Vector2>(), out Vector2Int pixel))
            {
                Pixel = pixel;
                PathProbe.Pixel = pixel;
            }
        }

        private void OnDrawGizmos()
        {
            if (Settings == null)
                return;

            uint pixelIndex = PathProbe.PixelIndex(RenderSize());
            int newest = NewestSlot(pixelIndex);
            for (int slot = 0; slot < PathProbe.Paths.Length; slot++)
            {
                if (IsProbedPath(slot, pixelIndex))
                    DrawPath(slot, slot == newest ? 1f : OlderAlpha);
            }
        }

        private void OnGUI()
        {
            if (!ShowPanel || Settings == null)
                return;

            _labelStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 14 };
            Rect image = PresentStage.FitInside(Settings.OutputResolution, new Vector2Int(Screen.width, Screen.height));
            Vector2Int renderSize = RenderSize();

            // the same size on screen whatever the Game view's resolution
            float scale = Screen.height / ReferenceHeight;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

            DrawCrosshair(image, renderSize, scale);
            DrawPanel(PathProbe.PixelIndex(renderSize), Screen.width / scale);
        }

        #region Helpers

        private Vector2Int RenderSize()
        {
            return Settings.RenderResolutionFor(Application.isPlaying);
        }

        /**
         * <summary>
         * Finds the render pixel under a screen position, through the same letterbox Present draws into.
         * </summary>
         * <param name="pointer">The position in screen pixels, from the bottom left.</param>
         * <param name="pixel">The render pixel under it.</param>
         * <returns>False when the position is outside the image.</returns>
         */
        private bool TryPixelAt(Vector2 pointer, out Vector2Int pixel)
        {
            Rect image = PresentStage.FitInside(Settings.OutputResolution, new Vector2Int(Screen.width, Screen.height));
            Vector2Int renderSize = RenderSize();
            Vector2 uv = (pointer - image.position) / image.size;

            pixel = new Vector2Int(Mathf.FloorToInt(uv.x * renderSize.x), Mathf.FloorToInt(uv.y * renderSize.y));
            return uv.x >= 0f && uv.y >= 0f && uv.x < 1f && uv.y < 1f;
        }

        private static bool IsProbedPath(int slot, uint pixelIndex)
        {
            GpuProbePath path = PathProbe.Paths[slot];
            return path.Filled != 0u && path.PixelIndex == pixelIndex;
        }

        private static int NewestSlot(uint pixelIndex)
        {
            int newest = -1;
            for (int slot = 0; slot < PathProbe.Paths.Length; slot++)
            {
                if (IsProbedPath(slot, pixelIndex) && (newest < 0 || PathProbe.Paths[slot].SampleIndex > PathProbe.Paths[newest].SampleIndex))
                    newest = slot;
            }


            return newest;
        }

        /**
         * <summary>
         * Draws one path's segments, its vertices and the shadow rays they sent.
         * </summary>
         * <param name="slot">The path's slot.</param>
         * <param name="alpha">How opaque to draw it.</param>
         */
        private void DrawPath(int slot, float alpha)
        {
            GpuProbePath path = PathProbe.Paths[slot];
            Color segment = path.Spectral != 0u ? Tint(path.Wavelengths.x) : Color.white; // the hero wavelength's hue
            Vector3 previous = path.Origin;

            for (int depth = 0; depth < (int)ProbeSizes.Vertices; depth++)
            {
                GpuProbeVertex vertex = PathProbe.Vertices[slot * (int)ProbeSizes.Vertices + depth];
                if (vertex.Event == (uint)ProbeEvent.None)
                    break;

                // an escaping ray stores a point a meter along it so we only draw its direction
                Vector3 end = vertex.Event == (uint)ProbeEvent.Escape ? previous + (vertex.Position - previous) * EscapeLength : vertex.Position;
                Gizmos.color = WithAlpha(segment, alpha);
                Gizmos.DrawLine(previous, end);

                Gizmos.color = WithAlpha(EventColor((ProbeEvent)vertex.Event), alpha);
                if (vertex.Event != (uint)ProbeEvent.Escape)
                    Gizmos.DrawSphere(vertex.Position, 0.004f);

                if (vertex.Shadow != (uint)ProbeShadow.None)
                {
                    Gizmos.color = WithAlpha(ShadowColor((ProbeShadow)vertex.Shadow), alpha * 0.8f);
                    Gizmos.DrawLine(vertex.Position, vertex.ShadowTarget);
                }

                previous = vertex.Position;
            }
        }

        private void DrawCrosshair(Rect image, Vector2Int renderSize, float scale)
        {
            // gui y counts down from the top and the image counts up from the bottom, classic
            float x = (image.x + (Pixel.x + 0.5f) / renderSize.x * image.width) / scale;
            float y = (Screen.height - (image.y + (Pixel.y + 0.5f) / renderSize.y * image.height)) / scale;

            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(x - 12f, y - 1f, 8f, 2f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(x + 4f, y - 1f, 8f, 2f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(x - 1f, y - 12f, 2f, 8f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(x - 1f, y + 4f, 2f, 8f), Texture2D.whiteTexture);
        }

        /**
         * <summary>
         * Draws the newest path's four wavelengths and the pixel's accumulated spectrum as colored bars.
         * </summary>
         * <param name="pixelIndex">The probed pixel's index.</param>
         * <param name="width">The screen's width in reference pixels.</param>
         */
        private void DrawPanel(uint pixelIndex, float width)
        {
            var panel = new Rect(width - PanelWidth - Margin, ReferenceHeight - PanelHeight - Margin, PanelWidth, PanelHeight);
            GUI.color = new Color(0f, 0f, 0f, 0.7f);
            GUI.DrawTexture(panel, Texture2D.whiteTexture);

            float[] spectrum = PathProbe.Spectrum;
            int bins = (int)ProbeSizes.SpectrumBins;
            float samples = spectrum[bins];

            GUI.color = Color.white;
            GUI.Label(new Rect(panel.x + 10f, panel.y + 6f, PanelWidth, 20f), $"Pixel ({Pixel.x}, {Pixel.y}), {samples:0} spectral samples", _labelStyle);

            int newest = NewestSlot(pixelIndex);
            if (newest >= 0 && PathProbe.Paths[newest].Spectral != 0u)
                DrawLanes(PathProbe.Paths[newest].Wavelengths, panel.x + 10f, panel.y + 30f);

            // each bin holds the sum of L / p so divide by the samples and the width to get radiance per nm
            float peak = 1e-6f;
            for (int bin = 0; bin < bins; bin++)
                peak = Mathf.Max(peak, spectrum[bin]);

            float barWidth = (PanelWidth - 20f) / bins;
            float baseline = panel.yMax - 26f;
            for (int bin = 0; bin < bins; bin++)
            {
                float height = spectrum[bin] / peak * PlotHeight;
                GUI.color = Tint((int)ProbeSizes.SpectrumStart + (bin + 0.5f) * (int)ProbeSizes.BinWidth);
                GUI.DrawTexture(new Rect(panel.x + 10f + bin * barWidth, baseline - height, Mathf.Max(barWidth - 0.5f, 1f), height), Texture2D.whiteTexture);
            }

            GUI.color = Color.white;
            float peakRadiance = samples > 0f ? peak / (samples * (int)ProbeSizes.BinWidth) : 0f;
            GUI.Label(new Rect(panel.x + 10f, baseline + 4f, PanelWidth, 20f), $"360 to 830 nm, peak {peakRadiance:0.0000} per nm", _labelStyle);
        }

        private void DrawLanes(Vector4 wavelengths, float x, float y)
        {
            for (int lane = 0; lane < 4; lane++)
            {
                GUI.color = Tint(wavelengths[lane]);
                GUI.DrawTexture(new Rect(x + lane * 90f, y + 3f, 14f, 14f), Texture2D.whiteTexture);

                GUI.color = Color.white;
                GUI.Label(new Rect(x + lane * 90f + 18f, y, 80f, 20f), $"{wavelengths[lane]:0.0} nm", _labelStyle);
            }
        }

        private static Color EventColor(ProbeEvent probeEvent)
        {
            if (probeEvent == ProbeEvent.Light)
                return Color.yellow;

            // a light the shadow ray already counted
            if (probeEvent == ProbeEvent.SkippedLight)
                return new Color(1f, 0.5f, 0f);

            return Color.white;
        }

        private static Color ShadowColor(ProbeShadow shadow)
        {
            if (shadow == ProbeShadow.Reached)
                return Color.yellow;

            return shadow == ProbeShadow.Blocked ? Color.red : Color.gray;
        }

        private static Color Tint(float lambda)
        {
            Vector3 rgb = Cie.WavelengthTint(lambda);
            return new Color(rgb.x, rgb.y, rgb.z).gamma; // gui colors are in display space
        }

        private static Color WithAlpha(Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }

        #endregion
    }
}
