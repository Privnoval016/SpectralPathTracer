using UnityEngine.Rendering;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * The shapes a light can have, each with its own way to pick a point on it.
     * </summary>
     */
    [GenerateHLSL]
    public enum LightShape
    {
        Quad = 0, // the unit square in its local XY plane
        Sphere = 1, // the unit sphere around its local origin
        Beam = 2 // the unit square in its local XY plane, lit along local +z only
    }
}
