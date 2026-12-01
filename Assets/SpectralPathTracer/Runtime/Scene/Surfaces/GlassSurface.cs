using System;
using UnityEngine;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * Clear glass that bends every ray by Snell's law, and reflects it when it can't get out.
     * </summary>
     */
    [Serializable]
    public class GlassSurface : Surface
    {
        #region Inspector Fields

        [field: Tooltip("How the index changes with wavelength; empty is clear glass of index 1.5.")]
        [field: SerializeReference, SubclassPicker] public IndexModel Index { get; private set; }

        [field: Tooltip("Thickness in meters over which the albedo color is what gets through; 0 is clear glass.")]
        [field: Min(0f)]
        [field: SerializeField] public float AbsorptionDistance { get; private set; } = 0f;

        #endregion

        public override void Pack(ref GpuMaterial material, SpectrumPool spectra)
        {
            material.Type = (int)MaterialType.Glass;
            IndexModel index = Index ?? IndexModel.Clear;
            material.SurfaceParams = new Vector4(
                index.IndexAt(IndexModel.DLine), // n_d, for RGB mode and clear glass
                index.Disperses ? spectra.AddSpectrumTable(Tabulate(index)) : -1f, // n per 5 nm, or -1
                0f,
                AbsorptionDistance);
        }

        #region Helpers

        private static float[] Tabulate(IndexModel index)
        {
            var values = new float[(int)SpectrumTables.Count];
            for (int i = 0; i < values.Length; i++)
                values[i] = index.IndexAt((int)SpectrumTables.FirstWavelength + i * (int)SpectrumTables.Step);


            return values;
        }

        #endregion
    }
}
