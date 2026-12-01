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
        Mirror = 1 // a delta that reflects in exactly one direction
    }
}
