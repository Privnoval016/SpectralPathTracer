using System;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * A matte surface that scatters light evenly whatever direction it arrives from.
     * </summary>
     */
    [Serializable]
    public class LambertSurface : Surface
    {
        public override void Pack(ref GpuMaterial material, SpectrumPool spectra)
        {
            material.Type = (int)MaterialType.Lambert;
        }
    }
}
