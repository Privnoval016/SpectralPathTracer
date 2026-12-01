using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpectralPathTracer
{
    [GenerateHLSL(needAccessors: false)]
    [StructLayout(LayoutKind.Sequential)]
    public struct GpuMaterial
    {
        public Vector4 AlbedoSpectrum; // sigmoid coefficients in xyz and 1 in w, first so every float4 starts on 16 bytes
        public Vector4 EmissionSpectrum; // sigmoid coefficients in xyz and the scale in w

        public Vector3 Albedo; // linear
        public Vector3 Emission; // linear radiance as the color times its strength
        public int Type; // MaterialType
        public int ReflectanceTable; // which measured spectrum in the spectrum buffer, or -1 for the sigmoid
        public int EmissionTable; // the same for emission, already scaled to the material's strength
        public int LineStart; // the lamp's first line in the line buffer
        public int LineCount; // how many lines it has, 0 for a smooth spectrum
        public int AlbedoTexture; // the albedo's slice in the texture arrays, or -1 for none
        public Vector4 SurfaceParams; // per surface, glass keeps n_d, its index table (or -1) and its absorption distance in x, y and w, and a metal its n and k tables in x and y
    }
}