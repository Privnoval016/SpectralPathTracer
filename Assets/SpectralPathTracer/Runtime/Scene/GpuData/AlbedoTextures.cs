using UnityEngine.Rendering;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * The size every albedo texture is resampled to, shared by the CPU that bakes them and the GPU that reads them.
     * </summary>
     */
    [GenerateHLSL]
    public enum AlbedoTextures
    {
        Size = 1024 // texels per side, a power of two so wrapping is just a bit mask
    }
}
