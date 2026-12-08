using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;

namespace SpectralPathTracer
{
    public class GenerateLightStage : ComputeStage
    {
        #region Private Fields

        private const string KernelName = "GenerateLight";

        #endregion

        private class PassData
        {
            public ComputeShader Shader;
            public int Kernel;
            public BufferHandle Rays;
            public BufferHandle LightPaths;
            public BufferHandle VertexCounts;
            public BufferHandle QueueA;
            public BufferHandle Counters;
            public BufferHandle Args;
            public BufferHandle Sums;
            public BufferHandle SplatRays;
            public readonly int[] Resolution = new int[2];
            public int WaveStart;
            public int RayCount;
            public uint SampleIndex;
            public int Groups;
            public BufferHandle Constants;
            public LocalKeyword SpectralKeyword;
            public bool Spectral;
            public SceneBuffers Scene;
        }

        public GenerateLightStage(ComputeShader shader) : base(shader, KernelName)
        {
        }

        /**
         * <summary>
         * Records the pass that starts one light path per slot in a wave from a point on a lamp.
         * </summary>
         * <param name="renderGraph">The render graph recording this frame.</param>
         * <param name="frame">This frame's context.</param>
         * <param name="scene">The scene's buffers, imported this frame.</param>
         * <param name="waveStart">The first pixel the wave covers.</param>
         * <param name="count">How many path slots the wave covers.</param>
         * <param name="sampleIndex">The sample the wave's paths belong to.</param>
         * <param name="sums">This frame's light path throughput sums.</param>
         * <param name="vertices">The wave's light vertex buffers.</param>
         * <returns>The light paths' buffers, valid for this frame's render graph.</returns>
         */
        public PathBuffers Record(RenderGraph renderGraph, in FrameContext frame, in SceneBuffers scene, int waveStart, int count, uint sampleIndex, BufferHandle sums, out LightVertexBuffers vertices)
        {
            PathBuffers paths = PathBuffers.Create(renderGraph, waveStart, count);
            vertices = LightVertexBuffers.Create(renderGraph, count, frame.Params.MaxLightVertices);

            using var builder = renderGraph.AddComputePass("Path Tracer: Generate Light", out PassData passData);

            passData.Shader = Shader;
            passData.Kernel = Kernel;
            passData.Rays = paths.Rays;
            passData.LightPaths = paths.Paths;
            passData.VertexCounts = vertices.Counts;
            passData.QueueA = paths.QueueA;
            passData.Counters = paths.Counters;
            passData.Args = paths.Args;
            passData.Sums = sums;
            passData.SplatRays = vertices.SplatRays;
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

            builder.UseBuffer(paths.Rays, AccessFlags.Write);
            builder.UseBuffer(paths.Paths, AccessFlags.Write);
            builder.UseBuffer(vertices.Counts, AccessFlags.Write);
            builder.UseBuffer(paths.QueueA, AccessFlags.Write);
            builder.UseBuffer(paths.Counters, AccessFlags.Write);
            builder.UseBuffer(paths.Args, AccessFlags.Write);
            builder.UseBuffer(sums, AccessFlags.ReadWrite);
            builder.UseBuffer(vertices.SplatRays, AccessFlags.Write);
            builder.UseBuffer(frame.Constants, AccessFlags.Read);
            scene.Declare(builder); // the lamps, their alias table and their emission
            builder.AllowGlobalStateModification(true); // the keyword is state on the shader, outside the graph's resources

            // static to reject captured variables from the outer scope
            builder.SetRenderFunc(static (PassData data, ComputeGraphContext context) =>
            {
                var cmd = context.cmd;
                SetSpectral(cmd, data.Shader, data.SpectralKeyword, data.Spectral);
                cmd.SetComputeBufferParam(data.Shader, data.Kernel, ShaderIDs.RaysID, data.Rays);
                cmd.SetComputeBufferParam(data.Shader, data.Kernel, ShaderIDs.LightPathsID, data.LightPaths);
                cmd.SetComputeBufferParam(data.Shader, data.Kernel, ShaderIDs.LightVertexCountsID, data.VertexCounts);
                cmd.SetComputeBufferParam(data.Shader, data.Kernel, ShaderIDs.QueueOutID, data.QueueA);
                cmd.SetComputeBufferParam(data.Shader, data.Kernel, ShaderIDs.CountersID, data.Counters);
                cmd.SetComputeBufferParam(data.Shader, data.Kernel, ShaderIDs.ArgsID, data.Args);
                cmd.SetComputeBufferParam(data.Shader, data.Kernel, ShaderIDs.LightSumsID, data.Sums);
                cmd.SetComputeBufferParam(data.Shader, data.Kernel, ShaderIDs.SplatRaysID, data.SplatRays);
                cmd.SetComputeIntParams(data.Shader, ShaderIDs.ResolutionID, data.Resolution);
                cmd.SetComputeIntParam(data.Shader, ShaderIDs.WaveStartID, data.WaveStart);
                cmd.SetComputeIntParam(data.Shader, ShaderIDs.RayCountID, data.RayCount);
                cmd.SetComputeIntParam(data.Shader, ShaderIDs.SampleIndexID, (int)data.SampleIndex); // the bits arrive unchanged in the uint uniform
                SetFrameConstants(cmd, data.Shader, data.Constants);
                data.Scene.Bind(cmd, data.Shader, data.Kernel);
                cmd.DispatchCompute(data.Shader, data.Kernel, data.Groups, 1, 1);
            });


            return paths;
        }
    }
}
