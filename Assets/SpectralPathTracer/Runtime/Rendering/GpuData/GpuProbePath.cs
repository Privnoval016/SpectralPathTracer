using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * One probed sample's path as a whole, padded to 64 bytes.
     * </summary>
     */
    [GenerateHLSL(needAccessors: false)]
    [StructLayout(LayoutKind.Sequential)]
    public struct GpuProbePath
    {
        public Vector4 Wavelengths; // nm per lane
        public Vector4 Radiance; // per lane once the path has ended
        public Vector3 Origin; // where the camera ray started
        public uint PixelIndex; // the pixel it was probed for
        public uint SampleIndex; // the sample it belongs to
        public uint Spectral; // 1 when the lanes are wavelengths
        public uint Filled; // 1 once a sample has written this slot
        public uint Padding1;
    }
}
