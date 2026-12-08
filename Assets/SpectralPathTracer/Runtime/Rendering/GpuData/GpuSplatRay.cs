using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * A light vertex's connection to the pinhole and the color it adds to its pixel when nothing blocks it.
     * </summary>
     */
    [GenerateHLSL(needAccessors: false)]
    [StructLayout(LayoutKind.Sequential)]
    public struct GpuSplatRay
    {
        public Vector3 Origin;
        public float MaxDistance; // 0 when the vertex doesn't connect
        public Vector3 Direction;
        public uint PixelIndex;
        public Vector3 Color; // in the sums' space, XYZ or linear sRGB
        public uint Depth; // the light vertex that made it, 0 for the lamp

        // size = 48, a multiple of 16
    }
}
