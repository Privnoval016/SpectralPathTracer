using UnityEngine;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * A light's emission resolved into a color and a table or lines when the spectrum isn't a sigmoid (for the GPU)
     * </summary>
     */
    public readonly struct ResolvedEmission
    {
        #region Properties

        public Vector3 Rgb { get; } // linear sRGB, for RGB mode and the sigmoid
        public float[] Table { get; } // the spectrum every 5 nm, or null
        public Vector4[] Lines { get; } // the Gaussian lines as (center, sigma, peak, 0), or null

        /**
         * <summary>
         * No emission at all.
         * </summary>
         */
        public static ResolvedEmission None => new ResolvedEmission(Vector3.zero);

        #endregion


        public ResolvedEmission(Vector3 rgb, float[] table = null, Vector4[] lines = null)
        {
            Rgb = rgb;
            Table = table;
            Lines = lines;
        }

        /**
         * <summary>
         * The emission's radiance at one wavelength, chosen the way EmissionSpectrum chooses on the GPU.
         * </summary>
         * <param name="lambda">The wavelength in nm.</param>
         * <param name="sigmoidTable">The table that fits a color to a sigmoid, or null.</param>
         * <returns>The emitted radiance.</returns>
         */
        public float At(float lambda, SigmoidTable sigmoidTable)
        {
            if (Lines != null)
            {
                float value = 0f;
                foreach (Vector4 line in Lines)
                    value += LineSpectrum.Gaussian(line, lambda);

                return value;
            }

            if (Table != null)
            {
                // the same 5 nm reading TabulatedAt does
                float position = Mathf.Clamp((lambda - (int)SpectrumTables.FirstWavelength) / (float)(int)SpectrumTables.Step, 0f, Table.Length - 1);
                int row = Mathf.Min((int)position, Table.Length - 2);

                return Mathf.Lerp(Table[row], Table[row + 1], position - row);
            }

            // an RGB light's white is D65 with the fitted shape on top
            Vector4 spectrum = sigmoidTable?.Unbounded(Rgb) ?? Vector4.zero;


            return SigmoidSpectrum.EvaluateScaled(spectrum, lambda) * Cie.D65At(lambda) * Cie.D65Scale();
        }
    }
}
