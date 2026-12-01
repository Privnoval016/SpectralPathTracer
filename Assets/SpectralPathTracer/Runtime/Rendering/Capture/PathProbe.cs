using Unity.Collections;
using UnityEngine;

namespace SpectralPathTracer
{
    // the path inspector's hook into the renderer, which records one pixel's paths and spectrum while Pixel is set
    public static class PathProbe
    {
        #region Properties

        public static Vector2Int? Pixel { get; set; } // in render pixels, or null to record nothing

        public static GpuProbePath[] Paths { get; } = new GpuProbePath[(int)ProbeSizes.Paths];
        public static GpuProbeVertex[] Vertices { get; } = new GpuProbeVertex[(int)ProbeSizes.Paths * (int)ProbeSizes.Vertices];
        public static float[] Spectrum { get; } = new float[(int)ProbeSizes.SpectrumBins + 1]; // the sample count sits after the bins

        public static int Version { get; private set; } // bumps with every readback so viewers know to redraw

        #endregion

        /**
         * <summary>
         * The probed pixel's index in a render of the given size.
         * </summary>
         * <param name="renderSize">The render size.</param>
         * <returns>The index, or uint.MaxValue when nothing inside the render is probed.</returns>
         */
        public static uint PixelIndex(Vector2Int renderSize)
        {
            if (!Pixel.HasValue)
                return uint.MaxValue;

            Vector2Int pixel = Pixel.Value;
            bool inside = pixel.x >= 0 && pixel.y >= 0 && pixel.x < renderSize.x && pixel.y < renderSize.y;


            return inside ? (uint)(pixel.y * renderSize.x + pixel.x) : uint.MaxValue;
        }

        internal static void ReportPaths(NativeArray<GpuProbePath> paths)
        {
            paths.CopyTo(Paths);
        }

        internal static void ReportVertices(NativeArray<GpuProbeVertex> vertices)
        {
            vertices.CopyTo(Vertices);
            Version++;
        }

        internal static void ReportSpectrum(NativeArray<float> spectrum)
        {
            spectrum.CopyTo(Spectrum);
        }
    }
}
