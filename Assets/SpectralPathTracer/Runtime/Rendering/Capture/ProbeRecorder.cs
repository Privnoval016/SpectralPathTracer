using System;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * Owns the path inspector's GPU records and reads them back while a pixel is probed.
     * </summary>
     */
    public class ProbeRecorder
    {
        #region Private Fields

        private readonly GpuProbePath[] _emptyPaths = new GpuProbePath[(int)ProbeSizes.Paths];
        private readonly float[] _emptySpectrum = new float[(int)ProbeSizes.SpectrumBins + 1];
        private readonly Action<AsyncGPUReadbackRequest> _onPaths = request => Report(request, r => PathProbe.ReportPaths(r.GetData<GpuProbePath>()));
        private readonly Action<AsyncGPUReadbackRequest> _onVertices = request => Report(request, r => PathProbe.ReportVertices(r.GetData<GpuProbeVertex>()));
        private readonly Action<AsyncGPUReadbackRequest> _onSpectrum = request => Report(request, r => PathProbe.ReportSpectrum(r.GetData<float>()));

        private GraphicsBuffer _paths;
        private GraphicsBuffer _vertices;
        private GraphicsBuffer _spectrum;
        private uint _pixelIndex = uint.MaxValue;

        #endregion

        private class ClearPassData
        {
            public BufferHandle Paths;
            public BufferHandle Spectrum;
            public GpuProbePath[] EmptyPaths;
            public float[] EmptySpectrum;
        }

        private class ReadbackPassData
        {
            public ProbeBuffers Probe;
            public Action<AsyncGPUReadbackRequest> OnPaths;
            public Action<AsyncGPUReadbackRequest> OnVertices;
            public Action<AsyncGPUReadbackRequest> OnSpectrum;
        }

        /**
         * <summary>
         * Imports the records, clearing them first when a different pixel is probed.
         * </summary>
         * <param name="renderGraph">The render graph recording this frame.</param>
         * <param name="pixelIndex">The probed pixel, or uint.MaxValue for none.</param>
         * <returns>The records for this frame's passes.</returns>
         */
        public ProbeBuffers Import(RenderGraph renderGraph, uint pixelIndex)
        {
            _paths ??= Create<GpuProbePath>((int)ProbeSizes.Paths, "PathTracerProbePaths");
            _vertices ??= Create<GpuProbeVertex>((int)ProbeSizes.Paths * (int)ProbeSizes.Vertices, "PathTracerProbeVertices");
            _spectrum ??= Create<float>((int)ProbeSizes.SpectrumBins + 1, "PathTracerProbeSpectrum");

            var probe = new ProbeBuffers(renderGraph.ImportBuffer(_paths), renderGraph.ImportBuffer(_vertices), renderGraph.ImportBuffer(_spectrum));
            if (pixelIndex != _pixelIndex)
                RecordClear(renderGraph, probe);

            _pixelIndex = pixelIndex;
            return probe;
        }

        /**
         * <summary>
         * Records readbacks of every record, which land in PathProbe a few frames later.
         * </summary>
         * <param name="renderGraph">The render graph recording this frame.</param>
         * <param name="probe">This frame's records.</param>
         */
        public void RecordReadback(RenderGraph renderGraph, in ProbeBuffers probe)
        {
            using var builder = renderGraph.AddUnsafePass("Path Tracer: Readback Probe", out ReadbackPassData passData);
            passData.Probe = probe;
            passData.OnPaths = _onPaths;
            passData.OnVertices = _onVertices;
            passData.OnSpectrum = _onSpectrum;

            builder.UseBuffer(probe.Paths, AccessFlags.Read);
            builder.UseBuffer(probe.Vertices, AccessFlags.Read);
            builder.UseBuffer(probe.Spectrum, AccessFlags.Read);
            builder.AllowPassCulling(false); // the readback writes nothing the graph can see
            builder.SetRenderFunc(static (ReadbackPassData data, UnsafeGraphContext context) =>
            {
                context.cmd.RequestAsyncReadback(data.Probe.Paths, data.OnPaths);
                context.cmd.RequestAsyncReadback(data.Probe.Spectrum, data.OnSpectrum);
                context.cmd.RequestAsyncReadback(data.Probe.Vertices, data.OnVertices); // last, since its report bumps the version
            });
        }

        public void Dispose()
        {
            _paths?.Release();
            _vertices?.Release();
            _spectrum?.Release();
            _paths = null;
            _vertices = null;
            _spectrum = null;
        }

        #region Helpers

        private static GraphicsBuffer Create<T>(int count, string name) where T : struct
        {
            return new GraphicsBuffer(GraphicsBuffer.Target.Structured, count, UnsafeUtility.SizeOf<T>()) { name = name };
        }

        /**
         * <summary>
         * Records a pass that empties the paths and the spectrum so a new pixel starts clean.
         * </summary>
         * <param name="renderGraph">The render graph recording this frame.</param>
         * <param name="probe">This frame's records.</param>
         */
        private void RecordClear(RenderGraph renderGraph, in ProbeBuffers probe)
        {
            using var builder = renderGraph.AddComputePass("Path Tracer: Clear Probe", out ClearPassData passData);
            passData.Paths = probe.Paths;
            passData.Spectrum = probe.Spectrum;
            passData.EmptyPaths = _emptyPaths;
            passData.EmptySpectrum = _emptySpectrum;

            builder.UseBuffer(probe.Paths, AccessFlags.Write);
            builder.UseBuffer(probe.Spectrum, AccessFlags.Write);
            builder.SetRenderFunc(static (ClearPassData data, ComputeGraphContext context) =>
            {
                context.cmd.SetBufferData(data.Paths, data.EmptyPaths);
                context.cmd.SetBufferData(data.Spectrum, data.EmptySpectrum);
            });
        }

        private static void Report(AsyncGPUReadbackRequest request, Action<AsyncGPUReadbackRequest> report)
        {
            if (!request.hasError)
                report(request);
        }

        #endregion
    }
}
