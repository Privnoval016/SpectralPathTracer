using System;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * A perfect mirror that reflects every ray in exactly one direction, with the material's albedo as its reflectance.
     * </summary>
     */
    [Serializable]
    public class MirrorSurface : Surface
    {
        public override void Pack(ref GpuMaterial material, SpectrumPool spectra)
        {
            material.Type = (int)MaterialType.Mirror;
        }
    }
}
