using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;

namespace SpectralPathTracer
{
    public class ShadowStage : ComputeStage
    {
        #region Private Fields

        private const string KernelName = "Shadow";

        #endregion

        private class PassData
        {
            public ComputeShader Shader;
            public int Kernel;
            public BufferHandle ShadowRays;
            public BufferHandle ShadowQueue;
            public BufferHandle Args;
            public BufferHandle Paths;

            public SceneBuffers Scene;
            public ProbeBuffers Probe;
        }

        public ShadowStage(ComputeShader shader) : base(shader, KernelName)
        {
            CheckGroupSize((int)QueueSizes.GroupSize);
        }

        /**
         * <summary>
         * Records the pass that traces this bounce's shadow rays and adds the light of each one nothing blocks.
         * </summary>
         * <param name="renderGraph">The render graph recording this frame.</param>
         * <param name="paths">The wave's shadow rays, path states and dispatch arguments.</param>
         * <param name="scene">The scene's buffers, imported this frame.</param>
         * <param name="probe">The path inspector's records.</param>
         */
        public void Record(RenderGraph renderGraph, in PathBuffers paths, in SceneBuffers scene, in ProbeBuffers probe)
        {
            using var builder = renderGraph.AddComputePass("Path Tracer: Shadow", out PassData passData);

            passData.Shader = Shader;
            passData.Kernel = Kernel;
            passData.ShadowRays = paths.ShadowRays;
            passData.ShadowQueue = paths.ShadowQueue;
            passData.Args = paths.Args;
            passData.Paths = paths.Paths;
            passData.Scene = scene;
            passData.Probe = probe;

            builder.UseBuffer(paths.ShadowRays, AccessFlags.Read);
            builder.UseBuffer(paths.ShadowQueue, AccessFlags.Read);
            builder.UseBuffer(paths.Args, AccessFlags.Read);
            builder.UseBuffer(paths.Paths, AccessFlags.ReadWrite);
            scene.Declare(builder);
            probe.Declare(builder);

            // static to reject captured variables from the outer scope
            builder.SetRenderFunc(static (PassData data, ComputeGraphContext context) =>
            {
                var cmd = context.cmd;
                cmd.SetComputeBufferParam(data.Shader, data.Kernel, ShaderIDs.ShadowRaysID, data.ShadowRays);
                cmd.SetComputeBufferParam(data.Shader, data.Kernel, ShaderIDs.ShadowQueueID, data.ShadowQueue);
                cmd.SetComputeBufferParam(data.Shader, data.Kernel, ShaderIDs.ArgsID, data.Args);
                cmd.SetComputeBufferParam(data.Shader, data.Kernel, ShaderIDs.PathsID, data.Paths);
                data.Scene.Bind(cmd, data.Shader, data.Kernel);
                data.Probe.Bind(cmd, data.Shader, data.Kernel);
                cmd.DispatchCompute(data.Shader, data.Kernel, data.Args, (uint)QueueOffsets.ShadowArgs); // its group counts sit after the bounce's
            });
        }
    }
}
