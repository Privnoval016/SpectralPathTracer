using System;
using UnityEngine.Rendering;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * Flags for a stored light vertex.
     * </summary>
     */
    [Flags]
    [GenerateHLSL]
    public enum LightVertexFlags
    {
        None = 0,
        FrontFace = 1, // the light arrived on the outside of the surface
        Delta = 2, // glass or a mirror which no connection can reach
        InFog = 4, // a point in a fog volume, ObjectIndex naming the volume
    }
}
