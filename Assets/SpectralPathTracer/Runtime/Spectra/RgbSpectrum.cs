using UnityEngine;

namespace SpectralPathTracer
{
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

            // a color outside srgb has a negative channel and no surface can reflect that
            if (method == Upsampling.Box)
                return Mathf.Max(0f, lambda < BlueGreenEdge ? rgb.z : lambda < GreenRedEdge ? rgb.y : rgb.x);


            return SigmoidSpectrum.EvaluateScaled(sigmoid, lambda);
        }
    }
}