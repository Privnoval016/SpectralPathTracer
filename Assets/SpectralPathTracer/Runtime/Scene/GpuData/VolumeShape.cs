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
        Box = 0, // the cube from -0.5 to 0.5 on each local axis
        Sphere = 1 // the sphere of radius 0.5 around its local origin
    }
}
