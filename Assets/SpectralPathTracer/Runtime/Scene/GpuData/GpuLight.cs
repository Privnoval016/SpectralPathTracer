using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpectralPathTracer
{
    [GenerateHLSL(needAccessors: false)]
    [StructLayout(LayoutKind.Sequential)]
    public struct GpuLight
    {
        public Matrix4x4 ShapeToWorld; // the unit square or unit sphere to world space
        public int Shape; // LightShape
        public int ObjectIndex; // the object this light is, for its normal and material
        public float Area; // in square meters, so a uniform point has pdf 1 / Area
        public float PickProbability; // the chance next-event estimation picks this light
    }
}
