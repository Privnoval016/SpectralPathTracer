using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * A fog volume as the GPU reads it, padded to 80 bytes.
     * </summary>
     */
    [GenerateHLSL(needAccessors: false)]
    [StructLayout(LayoutKind.Sequential)]
    public struct GpuVolume
    {
        public Matrix4x4 WorldToLocal; // into the unit shape's space
        public int Shape; // VolumeShape
        public float Extinction; // sigma_t per meter
        public float Padding0;
        public float Padding1;

        // size = 80, a multiple of 16
    }
}
