using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * One stored point of a light path and the light arriving there, 112 bytes with its MIS numbers.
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
        public uint Lanes; // PathFlags lane bits the light path still carries
        public uint Padding0;
        public Vector4 Throughput; // the light arriving here per lane
        public Vector4 MisVcm; // the light path's MIS running numbers at this vertex
        public Vector4 MisVc;

        // size = 112, a multiple of 16
    }
}
