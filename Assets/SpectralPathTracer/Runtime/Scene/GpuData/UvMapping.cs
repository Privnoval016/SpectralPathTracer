using UnityEngine.Rendering;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * How a shape turns a point on its surface into texture coordinates.
     * </summary>
     */
    [GenerateHLSL]
    public enum UvMapping
    {
        Quad = 0, // the unit square, stretched over the quad
        Sphere = 1, // longitude and latitude around the center
        Plane = 2, // local x and z, repeating every unit
        Mesh = 3 // the texture coordinates stored on the mesh's vertices
    }
}
