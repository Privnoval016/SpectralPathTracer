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
        Mirror = 1, // a delta that reflects in exactly one direction
        Glass = 2, // a delta that refracts by Snell's law, or reflects when it can't get out
        Metal = 3, // a delta that reflects by the Fresnel equations of a complex index
        ThinFilm = 4, // a delta soap film that reflects by interference or lets light straight through
        Grating = 5 // a delta that reflects into diffraction orders, each wavelength at its own angle
    }
}
