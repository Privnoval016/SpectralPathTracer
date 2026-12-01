using System;
using UnityEngine;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * Sellmeier's index, n^2 = 1 + sum B_i lambda^2 / (lambda^2 - C_i) with lambda in micrometres, from a catalog glass or custom coefficients.
     * </summary>
     */
    [Serializable]
    public class SellmeierIndex : IndexModel
    {
        /**
         * <summary>
         * Glasses with published Sellmeier coefficients.
         * </summary>
         */
        public enum CatalogGlass
        {
            Custom = 0,
            NBK7 = 1, // Schott N-BK7, the common crown
            NSF11 = 2, // Schott N-SF11, a very dispersive flint
            FusedSilica = 3, // Malitson 1965
            Diamond = 4 // Peter 1923
        }

        #region Private Fields

        // B1, B2, B3, C1, C2, C3 for each catalog glass, C in square micrometres
        private static readonly float[][] Catalog =
        {
            null,
            new[] { 1.03961212f, 0.231792344f, 1.01046945f, 0.00600069867f, 0.0200179144f, 103.560653f },
            new[] { 1.73759695f, 0.313747346f, 1.89878101f, 0.013188707f, 0.0623068142f, 155.23629f },
            new[] { 0.6961663f, 0.4079426f, 0.8974794f, 0.004679148f, 0.013512063f, 97.934003f },
            new[] { 0.3306f, 4.3356f, 0f, 0.030625f, 0.011236f, 0f }
        };

        #endregion

        #region Inspector Fields

        [field: Tooltip("A catalog glass, or Custom to use the coefficients below.")]
        [field: SerializeField] public CatalogGlass Glass { get; private set; } = CatalogGlass.NBK7;

        [field: Tooltip("Custom B1, B2, B3, C1, C2, C3 with C in square micrometres.")]
        [field: SerializeField] public float[] Coefficients { get; private set; } = new float[6];

        #endregion

        public override float IndexAt(float lambda)
        {
            float[] c = Glass == CatalogGlass.Custom ? Coefficients : Catalog[(int)Glass];
            float l2 = lambda * 0.001f * lambda * 0.001f;

            // each term is one resonance of the glass's electrons, two in the ultraviolet and one in the infrared
            float n2 = 1f;
            for (int i = 0; i < 3; i++)
                n2 += c[i] * l2 / (l2 - c[i + 3]);


            return Mathf.Sqrt(n2);
        }
    }
}
