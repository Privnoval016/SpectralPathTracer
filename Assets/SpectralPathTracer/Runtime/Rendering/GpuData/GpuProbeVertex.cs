using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * One vertex of a probed path and the shadow ray it sent.
     * </summary>
     */
    [GenerateHLSL(needAccessors: false)]
    [StructLayout(LayoutKind.Sequential)]
    public struct GpuProbeVertex
    {
        public Vector3 Position; // the hit, or a meter along a ray that escaped
        public uint Event; // ProbeEvent
        public Vector3 ShadowTarget; // the light point its shadow ray aimed at
        public uint Shadow; // ProbeShadow
        public Vector4 Throughput; // per lane when the path arrived here
    }
}
