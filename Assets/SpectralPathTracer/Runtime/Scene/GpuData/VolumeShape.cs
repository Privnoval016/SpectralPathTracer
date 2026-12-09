using UnityEngine.Rendering;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * The shapes a fog volume can fill.
     * </summary>
     */
    [GenerateHLSL]
    public enum VolumeShape
    {
        Box = 0, // cube from -0.5 to 0.5 on each local axis
        Sphere = 1 // sphere of radius 0.5 around the local origin
    }
}
