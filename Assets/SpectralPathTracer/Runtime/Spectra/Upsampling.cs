using UnityEngine;
using UnityEngine.Rendering;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * How a linear sRGB color becomes a spectrum in spectral mode.
     * </summary>
     */
    [GenerateHLSL]
    public enum Upsampling
    {
        Sigmoid = 0, // Jakob and Hanika's fitted sigmoid, exact under D65
        Smits = 1, // Smits' sums of seven basis spectra
        Box = 2 // one flat block per channel
    }

    public static class RgbSpectrum
    {
        #region Constants

        public const float BlueGreenEdge = 490f; // nm where a box spectrum's blue block ends
        public const float GreenRedEdge = 580f; // nm where its green block ends and red begins

        #endregion

        /**
         * <summary>
         * A linear sRGB color's spectrum at one wavelength, by the given method, the CPU twin of UpsampledSpectrum.
         * </summary>
         * <param name="method">The upsampling method.</param>
         * <param name="rgb">The linear sRGB color.</param>
         * <param name="sigmoid">The color's sigmoid coefficients with the scale in w, for the Sigmoid method.</param>
         * <param name="lambda">The wavelength in nm.</param>
         * <returns>The spectrum's value.</returns>
         */
        public static float At(Upsampling method, Vector3 rgb, Vector4 sigmoid, float lambda)
        {
            if (method == Upsampling.Smits)
                return SmitsSpectra.At(rgb, lambda);

            // a color outside sRGB has a negative channel, which no surface can reflect
            if (method == Upsampling.Box)
                return Mathf.Max(0f, lambda < BlueGreenEdge ? rgb.z : lambda < GreenRedEdge ? rgb.y : rgb.x);


            return SigmoidSpectrum.EvaluateScaled(sigmoid, lambda);
        }
    }
}
