using System;
using UnityEngine;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * A smooth metal whose color comes from its measured complex index of refraction n + ik.
     * </summary>
     */
    [Serializable]
    public class MetalSurface : Surface
    {
        #region Private Fields

        [NonSerialized] private bool _warned; // so a rebuild every frame doesn't spam the warning

        #endregion

        #region Inspector Fields

        [field: Tooltip("The real part of the index of refraction over wavelength.")]
        [field: SerializeField] public MeasuredSpectrum N { get; private set; }

        [field: Tooltip("The imaginary part, how strongly the metal absorbs light that gets in.")]
        [field: SerializeField] public MeasuredSpectrum K { get; private set; }

        #endregion

        public override void Pack(ref GpuMaterial material, SpectrumPool spectra)
        {
            // no tables means no index so it stays a plain gray mirror
            if (N == null || K == null)
            {
                if (!_warned)
                    Debug.LogWarning("A metal surface is missing its n or k spectrum so it renders as a gray mirror.");
                _warned = true;
                material.Type = (int)MaterialType.Mirror;
                return;
            }

            material.Type = (int)MaterialType.Metal;
            material.SurfaceParams = new Vector4(spectra.AddSpectrumTable(N.Resample()), spectra.AddSpectrumTable(K.Resample()), 0f, 0f);

            // rgb mode has no wavelengths so it gets the head-on color with Schlick's falloff
            material.Albedo = Cie.ReflectanceRgb(lambda => HeadOn(N.Evaluate(lambda), K.Evaluate(lambda)));
            material.ReflectanceTable = -1;
            material.AlbedoTexture = -1;
        }

        #region Helpers

        /**
         * <summary>
         * The share of light a metal reflects straight on.
         * </summary>
         * <param name="n">The real part of the index.</param>
         * <param name="k">The imaginary part.</param>
         * <returns>((n - 1)^2 + k^2) / ((n + 1)^2 + k^2).</returns>
         */
        private static float HeadOn(float n, float k)
        {
            return ((n - 1f) * (n - 1f) + k * k) / ((n + 1f) * (n + 1f) + k * k);
        }

        #endregion
    }
}
