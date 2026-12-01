using System;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * How a glass's index of refraction depends on wavelength.
     * </summary>
     */
    [Serializable]
    public abstract class IndexModel
    {
        #region Constants

        public const float DLine = 587.6f; // nm, the helium d line catalogs quote n_d at

        #endregion

        #region Properties

        public static IndexModel Clear { get; } = new CauchyIndex(); // what a glass without a model uses, n 1.5 everywhere

        /**
         * <summary>
         * Whether the index changes with wavelength, so a renderer needs a table instead of one number.
         * </summary>
         */
        public virtual bool Disperses => true;

        #endregion

        /**
         * <summary>
         * The index of refraction at one wavelength.
         * </summary>
         * <param name="lambda">The wavelength in nm.</param>
         * <returns>The index.</returns>
         */
        public abstract float IndexAt(float lambda);
    }
}
