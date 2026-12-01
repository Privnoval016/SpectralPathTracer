using System;
using UnityEngine;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * Clear glass that bends every ray by Snell's law, and reflects it when it can't get out.
     * </summary>
     */
    [Serializable]
    public class GlassSurface : Surface
    {
        #region Inspector Fields

        [field: Tooltip("Index of refraction, how many times slower light travels inside than in vacuum; Cauchy's A when the glass disperses.")]
        [field: Min(1f)]
        [field: SerializeField] public float Ior { get; private set; } = 1.5f;

        [field: Tooltip("Cauchy's B in square micrometres, how much the index rises toward blue; 0 is no dispersion.")]
        [field: Min(0f)]
        [field: SerializeField] public float Dispersion { get; private set; } = 0f;

        #endregion

        public override void Pack(ref GpuMaterial material, SpectrumPool spectra)
        {
            material.Type = (int)MaterialType.Glass;
            material.SurfaceParams = new Vector4(Ior, Dispersion, 0f, 0f); // Cauchy: n = A + B / lambda^2
        }
    }
}
