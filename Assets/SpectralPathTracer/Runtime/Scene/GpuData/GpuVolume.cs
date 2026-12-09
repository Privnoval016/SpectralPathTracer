using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * A fog volume as the GPU reads it, padded to 96 bytes.
     * </summary>
     */
    [GenerateHLSL(needAccessors: false)]
    [StructLayout(LayoutKind.Sequential)]
    public struct GpuVolume
    {
        public Matrix4x4 WorldToLocal; // into the unit shape's space
        public int Shape; // VolumeShape
        public float Extinction; // sigma_t per meter
        public float Albedo; // the share of extinction that scatters, sigma_s over sigma_t
        public float Anisotropy; // Henyey-Greenstein g, the mean cosine of a scattering turn
        public float WavelengthExponent; // p in sigma(lambda) = sigma(550) (550 / lambda)^p
        public int Placement; // VolumePlacement
        public float Padding1;
        public float Padding2;

        // size = 96, a multiple of 16
    }
}
