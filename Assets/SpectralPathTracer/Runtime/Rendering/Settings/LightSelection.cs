using UnityEngine.Rendering;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * How next-event estimation picks which light to aim at.
     * </summary>
     */
    [GenerateHLSL]
    public enum LightSelection
    {
        Uniform = 0, // every light equally likely
        Power = 1 // mostly by how much light each gives off
    }
}
