using UnityEngine;

namespace SpectralPathTracer
{
    // a box or sphere of fog that absorbs and scatters light
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public class FogVolume : MonoBehaviour
    {
        #region Inspector Fields

        [field: Tooltip("The shape the fog fills, scaled by the transform: a unit cube or a sphere of diameter 1.")]
        [field: SerializeField] public VolumeShape Shape { get; private set; } = VolumeShape.Box;

        [field: Tooltip("Whether the fog fills the space around glass, the inside of glass objects it overlaps, or both.")]
        [field: SerializeField] public VolumePlacement Placement { get; private set; } = VolumePlacement.OutsideGlass;

        [field: Tooltip("Extinction sigma_t per meter at 550 nm: light crossing d meters keeps exp(-sigma_t d).")]
        [field: Min(0f)]
        [field: SerializeField] public float Extinction { get; private set; } = 0.5f;

        [field: Tooltip("The share of extinction that scatters instead of absorbing, sigma_s over sigma_t; haze is near 1.")]
        [field: Range(0f, 1f)]
        [field: SerializeField] public float Albedo { get; private set; } = 0.9f;

        [field: Tooltip("Henyey-Greenstein g: 0 scatters evenly, toward 1 mostly forward and toward -1 mostly back.")]
        [field: Range(-0.95f, 0.95f)]
        [field: SerializeField] public float Anisotropy { get; private set; } = 0.5f;

        [field: Tooltip("p in sigma(lambda) = sigma(550 nm) (550 / lambda)^p: 0 gray fog, about 1.3 haze, 4 Rayleigh's blue sky.")]
        [field: Range(0f, 4f)]
        [field: SerializeField] public float WavelengthExponent { get; private set; } = 0f;

        #endregion

        #region Properties

        public GpuVolume Volume => new GpuVolume
        {
            WorldToLocal = transform.worldToLocalMatrix,
            Shape = (int)Shape,
            Placement = (int)Placement,
            Extinction = Extinction,
            Albedo = Albedo,
            Anisotropy = Anisotropy,
            WavelengthExponent = WavelengthExponent
        };

        #endregion

        private void OnEnable()
        {
            TracedRegistry.Register(this);
        }

        private void OnDisable()
        {
            TracedRegistry.Unregister(this);
        }

        private void OnValidate()
        {
            TracedRegistry.MarkChanged();
        }
    }
}
