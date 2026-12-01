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

        [field: Tooltip("Index of refraction, how many times slower light travels inside than in vacuum.")]
        [field: Min(1f)]
        [field: SerializeField] public float Ior { get; private set; } = 1.5f;

        #endregion

        public override void Pack(ref GpuMaterial material, SpectrumPool spectra)
        {
            material.Type = (int)MaterialType.Glass;
            material.SurfaceParams = new Vector4(Ior, 0f, 0f, 0f);
        }
    }
}
