using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * One box of a mesh's BVH, a leaf of triangles or a parent of two adjacent children.
     * </summary>
     */
    [GenerateHLSL(needAccessors: false)]
    [StructLayout(LayoutKind.Sequential)]
    public struct GpuBvhNode
    {
        public Vector3 Min;
        public int LeftOrFirst; // the left child, the right one just after it, or a leaf's first triangle
        public Vector3 Max;
        public int Count; // the leaf's triangle count, 0 for a parent

        // size = 32
    }
}
