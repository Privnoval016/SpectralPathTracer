using UnityEngine;

namespace SpectralPathTracer
{
    [CreateAssetMenu(fileName = "SpectralMaterial", menuName = "Spectral Path Tracer/Spectral Material")]
    public class SpectralMaterial : ScriptableObject
    {
        #region Inspector Fields

        [field: Tooltip("Fraction of incoming light the surface reflects (between 0 and 1).")]
        [field: ColorUsage(false, false)]
        [field: SerializeField] public Color Albedo { get; private set; } = DefaultAlbedo;

        [field: Tooltip("A measured reflectance that replaces the albedo color in both modes.")]
        [field: SerializeField] public MeasuredSpectrum ReflectanceSpectrum { get; private set; }

        [field: Tooltip("An sRGB texture that replaces the albedo in both modes; it needs Read/Write turned on.")]
        [field: SerializeField] public Texture2D AlbedoTexture { get; private set; }

        [field: Tooltip("How the surface scatters light; None is matte.")]
        [field: SerializeReference, SubclassPicker] public Surface Surface { get; private set; }

        [field: Header("Emission")]

        [field: Tooltip("Hue of the emitted light.")]
        [field: ColorUsage(false, false)]
        [field: SerializeField] public Color EmissionColor { get; private set; } = Color.white;

        [field: Tooltip("Emitted radiance scale; 0 means the surface doesn't glow.")]
        [field: Min(0f)]
        [field: SerializeField] public float EmissionStrength { get; private set; } = 0f;

        [field: Tooltip("A measured emission shape that replaces the emission color in both modes; strength still sets its brightness.")]
        [field: SerializeField] public MeasuredSpectrum EmissionSpectrum { get; private set; }

        #endregion

        #region Properties

        /**
         * <summary>
         * The albedo of new materials, and of shapes with no material.
         * </summary>
         */
        public static Color DefaultAlbedo { get; } = new Color(0.8f, 0.8f, 0.8f);

        /**
         * <summary>
         * The surface the material scatters with, matte when none is set.
         * </summary>
         */
        public Surface Scattering => Surface ?? Surface.Lambertian; // old materials from before surfaces existed have none

        #endregion

        private void OnValidate()
        {
            TracedRegistry.MarkChanged();
        }
    }
}