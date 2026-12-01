using System.Runtime.InteropServices;
using UnityEngine.Rendering;

namespace SpectralPathTracer
{
    [GenerateHLSL(needAccessors: false)]
    [StructLayout(LayoutKind.Sequential)]
    public struct GpuAliasEntry
    {
        public float Threshold; // below this the column picks itself
        public int Alias; // the other choice sharing this column
    }
}
