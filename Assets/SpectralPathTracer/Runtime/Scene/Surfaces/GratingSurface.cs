using System;
using UnityEngine;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * A reflective diffraction grating that sends light into a few orders, each wavelength of an order at its own angle.
     * </summary>
     */
    [Serializable]
    public class GratingSurface : Surface
    {
        #region Inspector Fields

        [field: Tooltip("Distance between grooves in nanometers; a CD's tracks are 1600 apart.")]
        [field: Min(100f)]
        [field: SerializeField] public float GrooveSpacing { get; private set; } = 1600f;

        [field: Tooltip("Grooves in circles around the object's origin like a CD, instead of straight lines crossed along its local x axis.")]
        [field: SerializeField] public bool Circular { get; private set; } = true;

        [field: Tooltip("The share of light in each first order, +1 and -1.")]
        [field: Range(0f, 0.5f)]
        [field: SerializeField] public float FirstOrder { get; private set; } = 0.2f;

        [field: Tooltip("The share of light in each second order, +2 and -2; order 0 gets what's left.")]
        [field: Range(0f, 0.5f)]
        [field: SerializeField] public float SecondOrder { get; private set; } = 0.05f;

        #endregion

        public override void Pack(ref GpuMaterial material, SpectrumPool spectra)
        {
            // both sides of both orders can't take more than all the light
            float sides = 2f * (FirstOrder + SecondOrder);
            float scale = sides > 1f ? 1f / sides : 1f;

            material.Type = (int)MaterialType.Grating;
            material.SurfaceParams = new Vector4(GrooveSpacing, Circular ? 1f : 0f, FirstOrder * scale, SecondOrder * scale);
        }
    }
}
