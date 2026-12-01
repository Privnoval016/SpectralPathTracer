using UnityEngine.Rendering;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * What happened at one vertex of a probed path.
     * </summary>
     */
    [GenerateHLSL]
    public enum ProbeEvent
    {
        None = 0, // the path never got this deep
        Bounce = 1, // a surface that gives off no light
        Light = 2, // a light whose emission was counted
        SkippedLight = 3, // a light the last shadow ray already counted
        Escape = 4 // the ray left the scene for the sky
    }
}
