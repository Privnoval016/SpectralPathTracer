using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;

namespace SpectralPathTracer
{
    public class GenerateStage : ComputeStage
    {
        #region Private Fields

        private const string KernelName = "Generate";

        #endregion

        private class PassData
        {
            public ComputeShader Shader;
            public int Kernel;
            public BufferHandle Rays;
            public BufferHandle Paths;
            public BufferHandle QueueA;
            public BufferHandle Counters;
            public BufferHandle Args;
            public readonly int[] Resolution = new int[2];
            public int WaveStart;
            public int RayCount;
            public uint SampleIndex;
            public int Groups;
            public BufferHandle Constants;
            public LocalKeyword SpectralKeyword;
            public bool Spectral;
            public SceneBuffers Scene;
            public ProbeBuffers Probe;
        }

        public GenerateStage(ComputeShader shader) : base(shader, KernelName)
        {
        }

        /**
         * <summary>
         * Records the pass that writes one camera ray per path slot in a wave and starts its path.
         * </summary>
         * <param name="renderGraph">The render graph recording this frame.</param>
         * <param name="frame">This frame's context.</param>
         * <param name="scene">The scene's buffers, imported this frame.</param>
         * <param name="waveStart">The first pixel the wave covers.</param>
         * <param name="count">How many pixels, and so path slots, the wave covers.</param>
         * <param name="sampleIndex">The sample the wave's paths belong to.</param>
         * <param name="probe">The path inspector's records.</param>
         * <returns>The wave's buffers, valid for this frame's render graph.</returns>
         */
        public PathBuffers Record(RenderGraph renderGraph, in FrameContext frame, in SceneBuffers scene, int waveStart, int count, uint sampleIndex, in ProbeBuffers probe)
        {
            PathBuffers paths = PathBuffers.Create(renderGraph, waveStart, count);

            using var builder = renderGraph.AddComputePass("Path Tracer: Generate", out PassData passData);

            passData.Shader = Shader;
            passData.Kernel = Kernel;
            passData.Rays = paths.Rays;
            passData.Paths = paths.Paths;
            passData.QueueA = paths.QueueA;
            passData.Counters = paths.Counters;
            passData.Args = paths.Args;
            passData.Resolution[0] = frame.RenderSize.x;
            passData.Resolution[1] = frame.RenderSize.y;
            passData.WaveStart = waveStart;
            passData.RayCount = count;
            passData.SampleIndex = sampleIndex;
            passData.Groups = GroupCount(count, GroupSizeX);
            passData.Constants = frame.Constants;
            passData.SpectralKeyword = SpectralKeyword;
            passData.Spectral = frame.Spectral;
            passData.Scene = scene;
            passData.Probe = probe;

            builder.UseBuffer(paths.Rays, AccessFlags.Write);
            builder.UseBuffer(paths.Paths, AccessFlags.Write);
            builder.UseBuffer(paths.QueueA, AccessFlags.Write);
            builder.UseBuffer(paths.Counters, AccessFlags.Write);
            builder.UseBuffer(paths.Args, AccessFlags.Write);
            builder.UseBuffer(frame.Constants, AccessFlags.Read);
            scene.Declare(builder); // spectral paths draw their wavelength from the scene's distribution
            probe.Declare(builder);
            builder.AllowGlobalStateModification(true); // the keyword is state on the shader, outside the graph's resources

            // static to reject captured variables from the outer scope
            builder.SetRenderFunc(static (PassData data, ComputeGraphContext context) =>
            {
                var cmd = context.cmd;
                SetSpectral(cmd, data.Shader, data.SpectralKeyword, data.Spectral);
                cmd.SetComputeBufferParam(data.Shader, data.Kernel, ShaderIDs.RaysID, data.Rays);
                cmd.SetComputeBufferParam(data.Shader, data.Kernel, ShaderIDs.PathsID, data.Paths);
                cmd.SetComputeBufferParam(data.Shader, data.Kernel, ShaderIDs.QueueOutID, data.QueueA);
                cmd.SetComputeBufferParam(data.Shader, data.Kernel, ShaderIDs.CountersID, data.Counters);
                cmd.SetComputeBufferParam(data.Shader, data.Kernel, ShaderIDs.ArgsID, data.Args);
                cmd.SetComputeIntParams(data.Shader, ShaderIDs.ResolutionID, data.Resolution);
                cmd.SetComputeIntParam(data.Shader, ShaderIDs.WaveStartID, data.WaveStart);
                cmd.SetComputeIntParam(data.Shader, ShaderIDs.RayCountID, data.RayCount);
                cmd.SetComputeIntParam(data.Shader, ShaderIDs.SampleIndexID, (int)data.SampleIndex); // the bits arrive unchanged in the uint uniform
                SetFrameConstants(cmd, data.Shader, data.Constants);
                data.Scene.Bind(cmd, data.Shader, data.Kernel);
                data.Probe.Bind(cmd, data.Shader, data.Kernel);
                cmd.DispatchCompute(data.Shader, data.Kernel, data.Groups, 1, 1);
            });

            return paths;
        }
    }
}