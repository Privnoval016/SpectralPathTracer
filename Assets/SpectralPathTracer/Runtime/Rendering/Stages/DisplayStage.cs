using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;

namespace SpectralPathTracer
{
    public class DisplayStage : ComputeStage
    {
        #region Private Fields

        private const string KernelName = "Display";

        #endregion

        private class PassData
        {
            public ComputeShader Shader;
            public int Kernel;
            public BufferHandle Accumulation;
            public BufferHandle SpectralAccumulation;
            public TextureHandle Display;
            public readonly int[] Resolution = new int[2];
            public int GroupsX;
            public int GroupsY;
            public BufferHandle Constants;
            public bool GamutMapping;
            public ToneMapping ToneMapping;
        }

        public DisplayStage(ComputeShader shader) : base(shader, KernelName)
        {
        }

        /**
         * <summary>
         * Records the pass that turns linear radiance into displayable values with exposure and then a clamp to [0, 1].
         * </summary>
         * <param name="renderGraph">The render graph recording this frame.</param>
         * <param name="frame">This frame's context.</param>
         * <param name="accumulation">The per-pixel sums of linear radiance.</param>
         * <param name="spectralAccumulation">The spectral image's sums in split screen, otherwise the same buffer.</param>
         * <param name="gamutMapping">Whether colors outside sRGB are desaturated in instead of clamped.</param>
         * <param name="toneMapping">How bright light rolls off.</param>
         * <returns>The display texture, valid for this frame's render graph.</returns>
         */
        public TextureHandle Record(RenderGraph renderGraph, in FrameContext frame, BufferHandle accumulation, BufferHandle spectralAccumulation, bool gamutMapping, ToneMapping toneMapping)
        {
            var desc = new TextureDesc(frame.RenderSize.x, frame.RenderSize.y)
            {
                format = GraphicsFormat.R16G16B16A16_SFloat,
                enableRandomWrite = true,
                clearBuffer = false,
                name = "PathTracerDisplay"
            };
            TextureHandle display = renderGraph.CreateTexture(desc);

            using var builder = renderGraph.AddComputePass("Path Tracer: Display", out PassData passData);

            passData.Shader = Shader;
            passData.Kernel = Kernel;
            passData.Accumulation = accumulation;
            passData.SpectralAccumulation = spectralAccumulation;
            passData.Display = display;
            passData.Resolution[0] = frame.RenderSize.x;
            passData.Resolution[1] = frame.RenderSize.y;
            passData.GroupsX = GroupCount(frame.RenderSize.x, GroupSizeX);
            passData.GroupsY = GroupCount(frame.RenderSize.y, GroupSizeY);
            passData.Constants = frame.Constants;
            passData.GamutMapping = gamutMapping;
            passData.ToneMapping = toneMapping;

            builder.UseBuffer(accumulation, AccessFlags.Read);
            if (frame.Params.SplitScreen)
                builder.UseBuffer(spectralAccumulation, AccessFlags.Read); // otherwise it is the buffer above, declared once
            builder.UseTexture(display, AccessFlags.Write);
            builder.UseBuffer(frame.Constants, AccessFlags.Read);

            // static to reject captured variables from the outer scope
            builder.SetRenderFunc(static (PassData data, ComputeGraphContext context) =>
            {
                var cmd = context.cmd;
                cmd.SetComputeBufferParam(data.Shader, data.Kernel, ShaderIDs.AccumulationID, data.Accumulation);
                cmd.SetComputeBufferParam(data.Shader, data.Kernel, ShaderIDs.SpectralAccumulationID, data.SpectralAccumulation);
                cmd.SetComputeTextureParam(data.Shader, data.Kernel, ShaderIDs.DisplayID, data.Display);
                cmd.SetComputeIntParams(data.Shader, ShaderIDs.ResolutionID, data.Resolution);
                SetFrameConstants(cmd, data.Shader, data.Constants);
                cmd.SetComputeIntParam(data.Shader, ShaderIDs.GamutMappingID, data.GamutMapping ? 1 : 0);
                cmd.SetComputeIntParam(data.Shader, ShaderIDs.ToneMappingID, (int)data.ToneMapping);
                cmd.DispatchCompute(data.Shader, data.Kernel, data.GroupsX, data.GroupsY, 1);
            });

            return display;
        }
    }
}