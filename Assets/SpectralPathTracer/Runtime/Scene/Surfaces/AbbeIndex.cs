using System;
using UnityEngine;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * An index given as a catalog n_d and Abbe number V_d, the optician's measure of dispersion, turned into Cauchy's A and B.
     * </summary>
     */
    [Serializable]
    public class AbbeIndex : IndexModel
    {
        #region Constants

        private const float FLine = 0.4861f; // um, hydrogen's F line
        private const float CLine = 0.6563f; // um, hydrogen's C line

        #endregion

        #region Inspector Fields

        [field: Tooltip("The index at the d line, 587.6 nm.")]
        [field: Min(1f)]
        [field: SerializeField] public float Nd { get; private set; } = 1.5168f;

        [field: Tooltip("The Abbe number (n_d - 1) / (n_F - n_C); lower means more dispersion.")]
        [field: Range(10f, 100f)]
        [field: SerializeField] public float Vd { get; private set; } = 64.17f;

        #endregion

        public override float IndexAt(float lambda)
        {
            // with Cauchy n_F - n_C = B (1/F^2 - 1/C^2) so the Abbe number fixes B and then n_d fixes A
            float b = (Nd - 1f) / (Vd * (1f / (FLine * FLine) - 1f / (CLine * CLine)));
            float d = DLine * 0.001f;
            float a = Nd - b / (d * d);

            float micrometres = lambda * 0.001f;
            return a + b / (micrometres * micrometres);
        }
    }
}
