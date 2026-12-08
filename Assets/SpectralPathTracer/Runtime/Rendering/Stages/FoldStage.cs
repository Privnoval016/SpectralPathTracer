using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;

namespace SpectralPathTracer
{
    public class FoldStage : ComputeStage
    {
        #region Private Fields

        private const string KernelName = "Fold";

        #endregion

        private class PassData
        {
            public ComputeShader Shader;
            public int Kernel;
            public BufferHandle Splats;
            public BufferHandle Accumulation;
            public int PixelCount;
            public float LightWeight;
            public int Groups;
        }

        public FoldStage(ComputeShader shader) : base(shader, KernelName)
        {
        }

        /**
         * <summary>
         * Records the pass that adds this frame's splats to the running sums.
         * </summary>
         * <param name="renderGraph">The render graph recording this frame.</param>
         * <param name="frame">This frame's context.</param>
         * <param name="splats">The splat buffer.</param>
         * <param name="accumulation">The per-pixel sums of every sample since the last reset.</param>
         */
        public void Record(RenderGraph renderGraph, in FrameContext frame, BufferHandle splats, BufferHandle accumulation)
        {
            using var builder = renderGraph.AddComputePass("Path Tracer: Fold Splats", out PassData passData);

            passData.Shader = Shader;
            passData.Kernel = Kernel;
            passData.Splats = splats;
            passData.Accumulation = accumulation;
            passData.PixelCount = frame.PixelCount;
            passData.LightWeight = frame.Params.LightWeight;
            passData.Groups = GroupCount(frame.PixelCount, GroupSizeX);

            builder.UseBuffer(splats, AccessFlags.ReadWrite);
            builder.UseBuffer(accumulation, AccessFlags.ReadWrite);

            // static to reject captured variables from the outer scope
            builder.SetRenderFunc(static (PassData data, ComputeGraphContext context) =>
            {
                var cmd = context.cmd;
                cmd.SetComputeBufferParam(data.Shader, data.Kernel, ShaderIDs.SplatsID, data.Splats);
                cmd.SetComputeBufferParam(data.Shader, data.Kernel, ShaderIDs.AccumulationID, data.Accumulation);
                cmd.SetComputeIntParam(data.Shader, ShaderIDs.PixelCountID, data.PixelCount);
                cmd.SetComputeFloatParam(data.Shader, ShaderIDs.LightWeightID, data.LightWeight);
                cmd.DispatchCompute(data.Shader, data.Kernel, data.Groups, 1, 1);
            });
        }
    }
}
