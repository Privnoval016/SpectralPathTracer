using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;

namespace SpectralPathTracer
{
    public class ShadeLightStage : ComputeStage
    {
        #region Private Fields

        private const string KernelName = "ShadeLight";

        #endregion

        private class PassData
        {
            public ComputeShader Shader;
            public int Kernel;
            public BufferHandle Rays;
            public BufferHandle Hits;
            public BufferHandle LightPaths;
            public BufferHandle Vertices;
            public BufferHandle VertexCounts;
            public int Depth;
            public BufferHandle QueueIn;
            public BufferHandle QueueOut;
            public BufferHandle Counters;
            public BufferHandle Args;
            public int QueueInOffset;
            public int QueueOutOffset;
            public BufferHandle Sums;
            public BufferHandle SplatRays;
            public readonly int[] Resolution = new int[2];

            public SceneBuffers Scene;
            public BufferHandle Constants;
            public LocalKeyword SpectralKeyword;
            public bool Spectral;
        }

        public ShadeLightStage(ComputeShader shader) : base(shader, KernelName)
        {
            CheckGroupSize((int)QueueSizes.GroupSize);
        }

        /**
         * <summary>
         * Records the pass that stores each queued light path's vertex and samples its next bounce.
         * </summary>
         * <param name="renderGraph">The render graph recording this frame.</param>
         * <param name="frame">This frame's context.</param>
         * <param name="paths">The light paths' rays, states and queues.</param>
         * <param name="vertices">The wave's light vertex buffers.</param>
         * <param name="scene">The scene's object and material buffers, imported this frame.</param>
         * <param name="depth">Which vertex this is with 1 the first hit.</param>
         * <param name="sums">This frame's light path throughput sums.</param>
         */
        public void Record(RenderGraph renderGraph, in FrameContext frame, in PathBuffers paths, in LightVertexBuffers vertices, in SceneBuffers scene, int depth, BufferHandle sums)
        {
            using var builder = renderGraph.AddComputePass("Path Tracer: Shade Light", out PassData passData);

            // both phases start in queue A so vertex d uses bounce d - 1
            WorkQueue queueIn = paths.QueueIn(depth - 1);
            WorkQueue queueOut = paths.QueueOut(depth - 1);

            passData.Shader = Shader;
            passData.Kernel = Kernel;
            passData.Rays = paths.Rays;
            passData.Hits = paths.Hits;
            passData.LightPaths = paths.Paths;
            passData.Vertices = vertices.Vertices;
            passData.VertexCounts = vertices.Counts;
            passData.Depth = depth;
            passData.QueueIn = queueIn.Slots;
            passData.QueueOut = queueOut.Slots;
            passData.Counters = paths.Counters;
            passData.Args = paths.Args;
            passData.QueueInOffset = queueIn.CountOffset;
            passData.QueueOutOffset = queueOut.CountOffset;
            passData.Sums = sums;
            passData.SplatRays = vertices.SplatRays;
            passData.Resolution[0] = frame.RenderSize.x;
            passData.Resolution[1] = frame.RenderSize.y;

            passData.Scene = scene;
            passData.Constants = frame.Constants;
            passData.SpectralKeyword = SpectralKeyword;
            passData.Spectral = frame.Spectral;

            builder.UseBuffer(paths.Rays, AccessFlags.ReadWrite);
            builder.UseBuffer(paths.Hits, AccessFlags.Read);
            builder.UseBuffer(paths.Paths, AccessFlags.ReadWrite);
            builder.UseBuffer(vertices.Vertices, AccessFlags.Write);
            builder.UseBuffer(vertices.Counts, AccessFlags.Write);
            builder.UseBuffer(queueIn.Slots, AccessFlags.Read);
            builder.UseBuffer(queueOut.Slots, AccessFlags.ReadWrite);
            builder.UseBuffer(paths.Counters, AccessFlags.ReadWrite);
            builder.UseBuffer(paths.Args, AccessFlags.Read);
            builder.UseBuffer(sums, AccessFlags.ReadWrite);
            builder.UseBuffer(vertices.SplatRays, AccessFlags.Write);
            scene.Declare(builder);
            builder.UseBuffer(frame.Constants, AccessFlags.Read);
            builder.AllowPassCulling(false); // nothing reads the vertices until cp-53 connects them
            builder.AllowGlobalStateModification(true); // the keyword is state on the shader, outside the graph's resources

            // static to reject captured variables from the outer scope
            builder.SetRenderFunc(static (PassData data, ComputeGraphContext context) =>
            {
                var cmd = context.cmd;
                SetSpectral(cmd, data.Shader, data.SpectralKeyword, data.Spectral);
                cmd.SetComputeBufferParam(data.Shader, data.Kernel, ShaderIDs.RaysID, data.Rays);
                cmd.SetComputeBufferParam(data.Shader, data.Kernel, ShaderIDs.HitsID, data.Hits);
                cmd.SetComputeBufferParam(data.Shader, data.Kernel, ShaderIDs.LightPathsID, data.LightPaths);
                cmd.SetComputeBufferParam(data.Shader, data.Kernel, ShaderIDs.LightVerticesID, data.Vertices);
                cmd.SetComputeBufferParam(data.Shader, data.Kernel, ShaderIDs.LightVertexCountsID, data.VertexCounts);
                cmd.SetComputeIntParam(data.Shader, ShaderIDs.DepthID, data.Depth);
                cmd.SetComputeBufferParam(data.Shader, data.Kernel, ShaderIDs.QueueInID, data.QueueIn);
                cmd.SetComputeBufferParam(data.Shader, data.Kernel, ShaderIDs.QueueOutID, data.QueueOut);
                cmd.SetComputeBufferParam(data.Shader, data.Kernel, ShaderIDs.CountersID, data.Counters);
                cmd.SetComputeIntParam(data.Shader, ShaderIDs.QueueInOffsetID, data.QueueInOffset);
                cmd.SetComputeIntParam(data.Shader, ShaderIDs.QueueOutOffsetID, data.QueueOutOffset);
                cmd.SetComputeBufferParam(data.Shader, data.Kernel, ShaderIDs.LightSumsID, data.Sums);
                cmd.SetComputeBufferParam(data.Shader, data.Kernel, ShaderIDs.SplatRaysID, data.SplatRays);
                cmd.SetComputeIntParams(data.Shader, ShaderIDs.ResolutionID, data.Resolution);
                data.Scene.Bind(cmd, data.Shader, data.Kernel);
                SetFrameConstants(cmd, data.Shader, data.Constants);
                cmd.DispatchCompute(data.Shader, data.Kernel, data.Args, 0); // the group count comes from the GPU
            });
        }
    }
}
