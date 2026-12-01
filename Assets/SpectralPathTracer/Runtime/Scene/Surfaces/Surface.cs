using System;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * How a material scatters light, which writes its own part of the material's GPU entry.
     * </summary>
     */
    [Serializable]
    public abstract class Surface
    {
        #region Properties

        public static Surface Lambertian { get; } = new LambertSurface(); // what a material without a surface scatters as

        #endregion

        /**
         * <summary>
         * Writes the surface's BSDF and its parameters into a material entry.
         * </summary>
         * <param name="material">The entry being built.</param>
         * <param name="spectra">The pool a surface adds its own tables to.</param>
         */
        public abstract void Pack(ref GpuMaterial material, SpectrumPool spectra);
    }
}
