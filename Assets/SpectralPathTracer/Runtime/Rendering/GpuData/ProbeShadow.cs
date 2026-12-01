using UnityEngine.Rendering;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * What became of a probed vertex's shadow ray.
     * </summary>
     */
    [GenerateHLSL]
    public enum ProbeShadow
    {
        None = 0, // no shadow ray, since the sample couldn't add light
        Sent = 1, // traced but not yet known
        Reached = 2, // nothing was in the way so its light was added
        Blocked = 3 // something stood between the surface and the light
    }
}
