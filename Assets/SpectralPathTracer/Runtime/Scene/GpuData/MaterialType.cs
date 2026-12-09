using UnityEngine.Rendering;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * Which BSDF a material samples and evaluates.
     * </summary>
     */
    [GenerateHLSL]
    public enum MaterialType
    {
        Lambert = 0, // matte, scattering evenly over the hemisphere
        Mirror = 1, // a delta, reflects in exactly one direction
        Glass = 2, // a delta, refracts by Snell's law or reflects when it can't get out
        Metal = 3, // a delta, reflects by the Fresnel equations of a complex index
        ThinFilm = 4, // a delta soap film, reflects by interference or lets light straight through
        Grating = 5 // a delta, reflects into diffraction orders with each wavelength at its own angle
    }
}
