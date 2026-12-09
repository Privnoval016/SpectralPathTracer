using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;

namespace SpectralPathTracer
{
    public class JoinStage : ComputeStage
    {
        #region Private Fields

        private const string KernelName = "JoinVertices";

        #endregion

        private class PassData
        {
            public ComputeShader Shader;
            public int Kernel;
            public BufferHandle Rays;
            public BufferHandle Hits;
            public BufferHandle Paths;
            public int Depth;
            public BufferHandle QueueIn;
            public BufferHandle Counters;
            public BufferHandle Args;
            public int QueueInOffset;
            public BufferHandle Vertices;
            public SceneBuffers Scene;
            public BufferHandle Constants;
            public LocalKeyword SpectralKeyword;
            public bool Spectral;
        }

        public JoinStage(ComputeShader shader) : base(shader, KernelName)
        {
            CheckGroupSize((int)QueueSizes.GroupSize);
        }

        /**
         * <summary>
         * Records the pass that joins each queued camera vertex to its slot's light vertices.
         * </summary>
         * <param name="renderGraph">The render graph recording this frame.</param>
         * <param name="frame">This frame's context.</param>
         * <param name="paths">The camera paths' rays, hits, states and queues.</param>
         * <param name="vertices">The wave's light vertex buffers.</param>
         * <param name="scene">The scene's object and material buffers, imported this frame.</param>
         * <param name="depth">Which hit along the camera paths this is with 0 the camera ray's.</param>
         */
        public void Record(RenderGraph renderGraph, in FrameContext frame, in PathBuffers paths, in LightVertexBuffers vertices, in SceneBuffers scene, int depth)
        {
            using var builder = renderGraph.AddComputePass("Path Tracer: Join Vertices", out PassData passData);

            WorkQueue queueIn = paths.QueueIn(depth);

            passData.Shader = Shader;
            passData.Kernel = Kernel;
            passData.Rays = paths.Rays;
            passData.Hits = paths.Hits;
            passData.Paths = paths.Paths;
            passData.Depth = depth;
            passData.QueueIn = queueIn.Slots;
            passData.Counters = paths.Counters;
            passData.Args = paths.Args;
            passData.QueueInOffset = queueIn.CountOffset;
            passData.Vertices = vertices.Vertices;
            passData.Scene = scene;
            passData.Constants = frame.Constants;
            passData.SpectralKeyword = SpectralKeyword;
            passData.Spectral = frame.Spectral;

            builder.UseBuffer(paths.Rays, AccessFlags.Read);
            builder.UseBuffer(paths.Hits, AccessFlags.Read);
            builder.UseBuffer(paths.Paths, AccessFlags.ReadWrite);
            builder.UseBuffer(queueIn.Slots, AccessFlags.Read);
            builder.UseBuffer(paths.Counters, AccessFlags.Read);
            builder.UseBuffer(paths.Args, AccessFlags.Read);
            builder.UseBuffer(vertices.Vertices, AccessFlags.Read);
            scene.Declare(builder);
            builder.UseBuffer(frame.Constants, AccessFlags.Read);
            builder.AllowGlobalStateModification(true); // the keyword is state on the shader, outside the graph's resources

            // static to reject captured variables from the outer scope
            builder.SetRenderFunc(static (PassData data, ComputeGraphContext context) =>
            {
                var cmd = context.cmd;
                SetSpectral(cmd, data.Shader, data.SpectralKeyword, data.Spectral);
                cmd.SetComputeBufferParam(data.Shader, data.Kernel, ShaderIDs.RaysID, data.Rays);
                cmd.SetComputeBufferParam(data.Shader, data.Kernel, ShaderIDs.HitsID, data.Hits);
                cmd.SetComputeBufferParam(data.Shader, data.Kernel, ShaderIDs.PathsID, data.Paths);
                cmd.SetComputeIntParam(data.Shader, ShaderIDs.DepthID, data.Depth);
                cmd.SetComputeBufferParam(data.Shader, data.Kernel, ShaderIDs.QueueInID, data.QueueIn);
                cmd.SetComputeBufferParam(data.Shader, data.Kernel, ShaderIDs.CountersID, data.Counters);
                cmd.SetComputeIntParam(data.Shader, ShaderIDs.QueueInOffsetID, data.QueueInOffset);
                cmd.SetComputeBufferParam(data.Shader, data.Kernel, ShaderIDs.StoredLightVerticesID, data.Vertices);
                data.Scene.Bind(cmd, data.Shader, data.Kernel);
                SetFrameConstants(cmd, data.Shader, data.Constants);
                cmd.DispatchCompute(data.Shader, data.Kernel, data.Args, 0); // the group count comes from the GPU
            });
        }
    }
}
