using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;

namespace SpectralPathTracer
{
    public class LightSumsStage : ComputeStage
    {
        #region Private Fields

        private const string KernelName = "SumLightVertices";

        #endregion

        private class PassData
        {
            public ComputeShader Shader;
            public int Kernel;
            public BufferHandle Vertices;
            public BufferHandle Sums;
            public int WaveStart;
            public int RayCount;
            public uint SampleIndex;
            public int Groups;
            public readonly int[] Resolution = new int[2];
            public BufferHandle Constants;
        }

        public LightSumsStage(ComputeShader shader) : base(shader, KernelName)
        {
        }

        /**
         * <summary>
         * Records the pass that adds every stored light vertex to its depth's sum.
         * </summary>
         * <param name="renderGraph">The render graph recording this frame.</param>
         * <param name="frame">This frame's context.</param>
         * <param name="vertices">The wave's light vertex buffers.</param>
         * <param name="sums">This frame's light path throughput sums.</param>
         * <param name="waveStart">The first pixel the wave covers.</param>
         * <param name="count">How many path slots the wave holds.</param>
         * <param name="sampleIndex">The sample the wave belongs to.</param>
         */
        public void Record(RenderGraph renderGraph, in FrameContext frame, in LightVertexBuffers vertices, BufferHandle sums, int waveStart, int count, uint sampleIndex)
        {
            using var builder = renderGraph.AddComputePass("Path Tracer: Sum Light Vertices", out PassData passData);

            passData.Shader = Shader;
            passData.Kernel = Kernel;
            passData.Vertices = vertices.Vertices;
            passData.Sums = sums;
            passData.WaveStart = waveStart;
            passData.RayCount = count;
            passData.SampleIndex = sampleIndex;
            passData.Groups = GroupCount(count, GroupSizeX);
            passData.Resolution[0] = frame.RenderSize.x;
            passData.Resolution[1] = frame.RenderSize.y;
            passData.Constants = frame.Constants;

            builder.UseBuffer(vertices.Vertices, AccessFlags.Read);
            builder.UseBuffer(sums, AccessFlags.ReadWrite);
            builder.UseBuffer(frame.Constants, AccessFlags.Read);

            // static to reject captured variables from the outer scope
            builder.SetRenderFunc(static (PassData data, ComputeGraphContext context) =>
            {
                var cmd = context.cmd;
                cmd.SetComputeBufferParam(data.Shader, data.Kernel, ShaderIDs.StoredLightVerticesID, data.Vertices);
                cmd.SetComputeBufferParam(data.Shader, data.Kernel, ShaderIDs.LightSumsID, data.Sums);
                cmd.SetComputeIntParam(data.Shader, ShaderIDs.WaveStartID, data.WaveStart);
                cmd.SetComputeIntParam(data.Shader, ShaderIDs.RayCountID, data.RayCount);
                cmd.SetComputeIntParam(data.Shader, ShaderIDs.SampleIndexID, (int)data.SampleIndex); // the bits arrive unchanged in the uint uniform
                cmd.SetComputeIntParams(data.Shader, ShaderIDs.ResolutionID, data.Resolution);
                SetFrameConstants(cmd, data.Shader, data.Constants);
                cmd.DispatchCompute(data.Shader, data.Kernel, data.Groups, 1, 1);
            });
        }
    }
}
