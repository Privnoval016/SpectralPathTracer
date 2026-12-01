using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * A ray from a surface to a point on a light, with the light it adds when nothing blocks it.
     * </summary>
     */
    [GenerateHLSL(needAccessors: false)]
    [StructLayout(LayoutKind.Sequential)]
    public struct GpuShadowRay
    {
        public Vector3 Origin;
        public float MaxDistance; // the ray stops just short of the light point
        public Vector3 Direction;
        public uint ProbeVertex; // the inspector record it reports to plus 1, or 0 for paths nobody probes
        public Vector4 Contribution; // per lane, added to the path's radiance when nothing blocks the ray
    }
}
