using System.Runtime.InteropServices;
using UnityEngine.Rendering;

namespace SpectralPathTracer
{
    [GenerateHLSL(needAccessors: false)]
    [StructLayout(LayoutKind.Sequential)]
    public struct GpuAliasEntry
    {
        public float Threshold; // below this the column just picks itself
        public int Alias; // the other choice in this column
    }
}
