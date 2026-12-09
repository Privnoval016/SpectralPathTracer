using UnityEngine;

namespace SpectralPathTracer
{
    [CreateAssetMenu(fileName = "PathTracerSettings", menuName = "Spectral Path Tracer/Path Tracer Settings")]
    public class PathTracerSettings : ScriptableObject
    {
        #region Constants

        public const int MaxBounceLimit = 64; // the most bounces the slider allows which the live path stats are sized for

        #endregion

        #region Inspector Fields
        
        [Header("Mode Settings")]
        
        [Tooltip("Whether to render the path tracer in edit mode.")]
        [SerializeField] private bool RenderInEditMode = true;
        [Tooltip("Whether to render the path tracer in play mode.")]
        [SerializeField] private bool RenderInPlayMode = true;

        [Tooltip("Fraction of the output resolution rendered in Edit Mode.")]
        [SerializeField, Range(0.1f, 1f)] private float editModeScale = 0.5f;

        [Tooltip("Fraction of the output resolution rendered in Play Mode and builds.")]
        [SerializeField, Range(0.1f, 1f)] private float playModeScale = 1f;


        [field: Header("Renderer Settings")]

        [field: Tooltip("Whether to pause the path tracer.")]
        [field: SerializeField] public bool Paused { get; private set; } = false;

        [field: Tooltip("Size of the final image in pixels, independent of the Game view size.")]
        [field: SerializeField] public Vector2Int OutputResolution { get; private set; } = new Vector2Int(1920, 1080);

        [field: Tooltip("How many times a path may bounce after the camera ray's first hit.")]
        [field: Range(0, MaxBounceLimit)]
        [field: SerializeField] public int MaxBounces { get; private set; } = 16;

        [field: Tooltip("End dim paths at random and boost the survivors, so long paths cost less without darkening the image.")]
        [field: SerializeField] public bool RussianRoulette { get; private set; } = true;

        [field: Tooltip("Place each sample at a random spot inside its pixel, which anti-aliases edges as samples accumulate.")]
        [field: SerializeField] public bool PixelJitter { get; private set; } = true;

        [field: Tooltip("Carry four wavelengths per path instead of RGB colors.")]
        [field: SerializeField] public bool Spectral { get; private set; } = false;

        [field: Tooltip("Render both modes every frame, RGB left of the divider and spectral right of it.")]
        [field: SerializeField] public bool SplitScreen { get; private set; } = false;

        [field: Tooltip("Whether the divider runs down the image or across it.")]
        [field: SerializeField] public SplitAxis SplitAxis { get; private set; } = SplitAxis.Vertical;

        [field: Tooltip("Where the divider sits, as a fraction of the image width from the left.")]
        [field: Range(0f, 1f)]
        [field: SerializeField] public float SplitPosition { get; private set; } = 0.5f;

        [field: Tooltip("Trace every spectral path at one fixed wavelength instead of random ones.")]
        [field: SerializeField] public bool LockWavelength { get; private set; } = false;

        [field: Tooltip("The wavelength in nm every spectral path traces while locked.")]
        [field: Range(Cie.FirstWavelength, Cie.LastWavelength)]
        [field: SerializeField] public float LockedWavelength { get; private set; } = 550f;

        [field: Tooltip("How much of the wavelength distribution follows the scene's lights; the rest follows the eye.")]
        [field: Range(0f, 1f)]
        [field: SerializeField] public float LightShare { get; private set; } = 0.5f;

        [field: Tooltip("Spread each pixel's wavelength draws evenly over its samples instead of drawing them independently.")]
        [field: SerializeField] public bool StratifyWavelengths { get; private set; } = true;

        [field: Tooltip("How colors picked in RGB (albedos, textures, color lights, the sky) become spectra in spectral mode.")]
        [field: SerializeField] public Upsampling Upsampling { get; private set; } = Upsampling.Sigmoid;

        [field: Tooltip("How next-event estimation picks a light, evenly or by how much light each one gives off.")]
        [field: SerializeField] public LightSelection LightSelection { get; private set; } = LightSelection.Power;

        [field: Tooltip("Which paths make the image: camera paths, light paths from the lamps, or both added or averaged.")]
        [field: SerializeField] public Strategy Strategy { get; private set; } = Strategy.PathTracing;

        [field: Tooltip("Show the light of one (s, t) strategy alone, s vertices from the light side and t from the camera side.")]
        [field: SerializeField] public bool ShowOneStrategy { get; private set; } = false;

        [field: Tooltip("s, the vertices the shown strategy takes from the light side, the lamp point included.")]
        [field: Range(0, MaxBounceLimit + 1)]
        [field: SerializeField] public int ViewLightVertices { get; private set; } = 1;

        [field: Tooltip("t, the vertices the shown strategy takes from the camera side, the pinhole included.")]
        [field: Range(1, MaxBounceLimit + 2)]
        [field: SerializeField] public int ViewCameraVertices { get; private set; } = 2;

        [field: Tooltip("Weight the shown strategy by MIS so every view adds up to the image, or show all it finds alone.")]
        [field: SerializeField] public bool ViewWeighted { get; private set; } = true;

        [field: Tooltip("How many vertices each light path stores before it stops.")]
        [field: Range(1, MaxBounceLimit)]
        [field: SerializeField] public int MaxLightVertices { get; private set; } = 6;

        [field: Tooltip("Stop accumulating after this many samples per pixel; 0 keeps going forever.")]
        [field: Min(0)]
        [field: SerializeField] public int TargetSamples { get; private set; } = 1024;

        [field: Tooltip("GPU time to aim for per frame in milliseconds; 0 runs one full sample every frame.")]
        [field: Min(0f)]
        [field: SerializeField] public float FrameBudgetMs { get; private set; } = 33f;

        [field: Header("Display")]

        [field: Tooltip("Brightness in stops, where each +1 doubles it, 0 leaves the radiance unchanged.")]
        [field: Range(-10f, 10f)]
        [field: SerializeField] public float Exposure { get; private set; } = 0f;

        [field: Tooltip("Bring colors outside sRGB in by mixing them with gray of the same luminance instead of clamping each channel.")]
        [field: SerializeField] public bool GamutMapping { get; private set; } = false;

        [field: Tooltip("How bright light rolls off into the screen's range, after exposure.")]
        [field: SerializeField] public ToneMapping ToneMapping { get; private set; } = ToneMapping.None;

        [field: Tooltip("Shows a linear gray ramp instead of the image, to check that sRGB encoding happens exactly once.")]
        [field: SerializeField] public bool ShowGrayRamp { get; private set; } = false;

        [field: Tooltip("Replace the image with one wavelength per column, 380 to 780 nm at equal power.")]
        [field: SerializeField] public bool ShowSpectrumStrip { get; private set; } = false;


        #endregion

        #region Properties

        public float OutputAspectRatio => (float)OutputResolution.x / OutputResolution.y;

        #endregion

        /**
         * <summary>
         * Whether the path tracer renders in Play Mode or Edit Mode.
         * </summary>
         * <param name="isPlaying">Whether the Editor is in Play Mode.</param>
         * <returns>True if it renders in that mode.</returns>
         */
        public bool IsEnabledFor(bool isPlaying) => isPlaying ? RenderInPlayMode : RenderInEditMode;

        /**
         * <summary>
         * The resolution to render at in Play Mode or Edit Mode.
         * </summary>
         * <param name="isPlaying">Whether the Editor is in Play Mode.</param>
         * <returns>The render resolution.</returns>
         */
        public Vector2Int RenderResolutionFor(bool isPlaying)
        {
            float scale = isPlaying ? playModeScale : editModeScale;
            return new Vector2Int(
                Mathf.Max(1, Mathf.RoundToInt(OutputResolution.x * scale)),
                Mathf.Max(1, Mathf.RoundToInt(OutputResolution.y * scale)));
        }
    }
}