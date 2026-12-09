using System;
using UnityEngine;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * A free-standing soap film with air on both sides, colored by interference between its two faces.
     * </summary>
     */
    [Serializable]
    public class ThinFilmSurface : Surface
    {
        #region Inspector Fields

        [field: Tooltip("The film's index of refraction; soapy water is about 1.33.")]
        [field: Min(1f)]
        [field: SerializeField] public float FilmIndex { get; private set; } = 1.33f;

        [field: Tooltip("The film's thickness in nanometers at the top, where it has drained thinnest.")]
        [field: Min(0f)]
        [field: SerializeField] public float TopThickness { get; private set; } = 200f;

        [field: Tooltip("Nanometers the film gains from top to bottom as the liquid drains down.")]
        [field: Min(0f)]
        [field: SerializeField] public float Drainage { get; private set; } = 700f;

        [field: Tooltip("Nanometers the swirls add or take away; turning the shape drifts them.")]
        [field: Min(0f)]
        [field: SerializeField] public float Swirl { get; private set; } = 150f;

        #endregion

        public override void Pack(ref GpuMaterial material, SpectrumPool spectra)
        {
            material.Type = (int)MaterialType.ThinFilm;
            material.SurfaceParams = new Vector4(FilmIndex, TopThickness, Drainage, Swirl);
        }
    }
}
