using UnityEngine;

namespace SpectralPathTracer
{
    // a box or sphere of homogeneous fog that dims every segment crossing it
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public class FogVolume : MonoBehaviour
    {
        #region Inspector Fields

        [field: Tooltip("The shape the fog fills, scaled by the transform: a unit cube or a sphere of diameter 1.")]
        [field: SerializeField] public VolumeShape Shape { get; private set; } = VolumeShape.Box;

        [field: Tooltip("Extinction sigma_t per meter: light crossing d meters keeps exp(-sigma_t d).")]
        [field: Min(0f)]
        [field: SerializeField] public float Extinction { get; private set; } = 0.5f;

        #endregion

        #region Properties

        public GpuVolume Volume => new GpuVolume
        {
            WorldToLocal = transform.worldToLocalMatrix,
            Shape = (int)Shape,
            Extinction = Extinction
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
