using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpectralPathTracer
{
    [GenerateHLSL(needAccessors: false)]
    [StructLayout(LayoutKind.Sequential)]
    public struct GpuHit
    {
        public float T;
        public uint Hit;
        public int ObjectIndex; // -1 on a miss
        public uint Primitive; // the triangle a mesh hit
        public Vector2 Barycentric; // the hit's weights on the triangle's second and third corners
    }
}