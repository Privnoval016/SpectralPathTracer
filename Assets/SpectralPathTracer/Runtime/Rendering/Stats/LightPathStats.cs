using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;

namespace SpectralPathTracer
{
    public class LightPathStats
    {
        #region Private Fields

        private readonly uint[] _zeroCounts = new uint[LivePathStats.MaxDepths];
        private readonly uint[] _zeroSums = new uint[LivePathStats.MaxDepths * 3];
        private readonly Action<AsyncGPUReadbackRequest> _onCounts;
        private readonly Action<AsyncGPUReadbackRequest> _onSums;

        private GraphicsBuffer _counts;
        private GraphicsBuffer _sums;

        #endregion

        private class ClearPassData
        {
            public BufferHandle Counts;
            public BufferHandle Sums;
            public uint[] ZeroCounts;
            public uint[] ZeroSums;
        }

        private class ReadbackPassData
        {
            public BufferHandle Counts;
            public BufferHandle Sums;
            public Action<AsyncGPUReadbackRequest> OnCounts;
            public Action<AsyncGPUReadbackRequest> OnSums;
        }

        public LightPathStats()
        {
            // cached so readbacks dont allocate a new delegate every frame
            _onCounts = OnCounts;
            _onSums = OnSums;
        }

        /**
         * <summary>
         * Records a clear pass that empties this frame's light path counts and sums.
         * </summary>
         * <param name="renderGraph">The render graph recording this frame.</param>
         * <returns>This frame's counts and sums.</returns>
         */
        public LightStatsBuffers RecordClear(RenderGraph renderGraph)
        {
            // raw so Args can add to the counts and splats to the sums
            _counts ??= new GraphicsBuffer(GraphicsBuffer.Target.Raw, LivePathStats.MaxDepths, sizeof(uint)) { name = "PathTracerLightPathCounts" };
            _sums ??= new GraphicsBuffer(GraphicsBuffer.Target.Raw, LivePathStats.MaxDepths * 3, sizeof(uint)) { name = "PathTracerLightPathSums" };

            var stats = new LightStatsBuffers(renderGraph.ImportBuffer(_counts), renderGraph.ImportBuffer(_sums));

            using var builder = renderGraph.AddComputePass("Path Tracer: Clear Light Stats", out ClearPassData passData);
            passData.Counts = stats.Counts;
            passData.Sums = stats.Sums;
            passData.ZeroCounts = _zeroCounts;
            passData.ZeroSums = _zeroSums;
            builder.UseBuffer(stats.Counts, AccessFlags.Write);
            builder.UseBuffer(stats.Sums, AccessFlags.Write);
            builder.SetRenderFunc(static (ClearPassData data, ComputeGraphContext context) =>
            {
                context.cmd.SetBufferData(data.Counts, data.ZeroCounts);
                context.cmd.SetBufferData(data.Sums, data.ZeroSums);
            });


            return stats;
        }

        /**
         * <summary>
         * Records a readback pass that adds this frame's counts and sums to the running totals.
         * </summary>
         * <param name="renderGraph">The render graph recording this frame.</param>
         * <param name="stats">This frame's counts and sums.</param>
         */
        public void RecordReadback(RenderGraph renderGraph, in LightStatsBuffers stats)
        {
            using var builder = renderGraph.AddUnsafePass("Path Tracer: Readback Light Stats", out ReadbackPassData passData);
            passData.Counts = stats.Counts;
            passData.Sums = stats.Sums;
            passData.OnCounts = _onCounts;
            passData.OnSums = _onSums;
            builder.UseBuffer(stats.Counts, AccessFlags.Read);
            builder.UseBuffer(stats.Sums, AccessFlags.Read);
            builder.AllowPassCulling(false); // the readback writes nothing the graph can see
            builder.SetRenderFunc(static (ReadbackPassData data, UnsafeGraphContext context) =>
            {
                context.cmd.RequestAsyncReadback(data.Counts, data.OnCounts);
                context.cmd.RequestAsyncReadback(data.Sums, data.OnSums);
            });
        }

        public void Dispose()
        {
            _counts?.Release();
            _sums?.Release();
            _counts = null;
            _sums = null;
        }

        private void OnCounts(AsyncGPUReadbackRequest request)
        {
            if (request.hasError)
                return;

            LightPathTotals.AddCounts(request.GetData<uint>());
        }

        private void OnSums(AsyncGPUReadbackRequest request)
        {
            if (request.hasError)
                return;

            LightPathTotals.AddSums(request.GetData<uint>());
        }
    }
}
