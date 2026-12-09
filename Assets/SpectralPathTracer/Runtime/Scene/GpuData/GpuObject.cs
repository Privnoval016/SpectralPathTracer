using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpectralPathTracer
{
    [GenerateHLSL(needAccessors: false)]
    [StructLayout(LayoutKind.Sequential)]
    public struct GpuObject
    {
        public Matrix4x4 Quadric; // world space: M^-T Q_local M^-1
        public Matrix4x4 WorldToLocal;
        public int Type; // ShapeType
        public int MaterialIndex;
        public int LightId; // -1 if it isn't a light
        public int UvMapping; // UvMapping
        public int PlaneStart; // the shape's first plane in the plane table
        public int PlaneCount; // 0 if not convex
        public int MeshNodeStart; // a mesh's root node in the mesh node table
        public int Padding0; // 160 bytes, a multiple of 16
    }
}