using System;
using UnityEngine;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * Cauchy's two-term index, n = A + B / lambda^2 with lambda in micrometres.
     * </summary>
     */
    [Serializable]
    public class CauchyIndex : IndexModel
    {
        #region Inspector Fields

        [field: Tooltip("The index far into the infrared, where B / lambda^2 vanishes.")]
        [field: Min(1f)]
        [field: SerializeField] public float A { get; private set; } = 1.5f;

        [field: Tooltip("In square micrometres, how much the index rises toward blue; 0 is no dispersion.")]
        [field: Min(0f)]
        [field: SerializeField] public float B { get; private set; } = 0f;

        #endregion

        #region Properties

        public override bool Disperses => B > 0f;

        #endregion

        public CauchyIndex()
        {
        }

        public CauchyIndex(float a, float b)
        {
            A = a;
            B = b;
        }

        public override float IndexAt(float lambda)
        {
            float micrometres = lambda * 0.001f;
            return A + B / (micrometres * micrometres);
        }
    }
}
