using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * One stored point of a light path and the light arriving there, padded to 80 bytes.
     * </summary>
     */
    [GenerateHLSL(needAccessors: false)]
    [StructLayout(LayoutKind.Sequential)]
    public struct GpuLightVertex
    {
        public Vector3 Position;
        public int ObjectIndex; // gives the material and the light id
        public Vector3 Facing; // the normal on the side the light arrived from
        public uint Flags; // LightVertexFlags bits
        public Vector3 Incoming; // toward the previous vertex
        public uint Depth; // from 1 at the light path's first hit
        public Vector2 Uv;
        public Vector2 Reserved; // kept for BDPT's MIS
        public Vector4 Throughput; // the light arriving here per lane

        // size = 80, a multiple of 16
    }
}
