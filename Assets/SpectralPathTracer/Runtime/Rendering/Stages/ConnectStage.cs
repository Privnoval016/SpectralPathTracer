using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;

namespace SpectralPathTracer
{
    public class ConnectStage : ComputeStage
    {
        #region Private Fields

        private const string KernelName = "SplatVisible";
        private const string VisibilityKernelName = "TestVisibility";

        private readonly int _visibilityKernel;

        #endregion

        private class PassData
        {
            public ComputeShader Shader;
            public int VisibilityKernel;
            public int SplatKernel;
            public BufferHandle SplatRays;
            public BufferHandle Visible;
            public BufferHandle Splats;
            public int RayCount;
            public uint SampleIndex;
            public int Depth;
            public int Groups;
            public SceneBuffers Scene;
        }

        public ConnectStage(ComputeShader shader) : base(shader, KernelName)
        {
            _visibilityKernel = shader.FindKernel(VisibilityKernelName);
        }

        /**
         * <summary>
         * Records the pass that tests every slot's connection from one depth and splats the visible ones.
         * </summary>
         * <param name="renderGraph">The render graph recording this frame.</param>
         * <param name="paths">The light paths' buffers.</param>
         * <param name="vertices">The wave's light vertex buffers.</param>
         * <param name="scene">The scene's buffers, imported this frame.</param>
         * <param name="splats">The image's splat buffer.</param>
         * <param name="sampleIndex">The sample the wave's paths belong to.</param>
         * <param name="depth">0 for the lamps, then each vertex from 1.</param>
         */
        public void Record(RenderGraph renderGraph, in PathBuffers paths, in LightVertexBuffers vertices, in SceneBuffers scene, BufferHandle splats, uint sampleIndex, int depth)
        {
            using var builder = renderGraph.AddComputePass("Path Tracer: Connect", out PassData passData);

            passData.Shader = Shader;
            passData.VisibilityKernel = _visibilityKernel;
            passData.SplatKernel = Kernel;
            passData.SplatRays = vertices.SplatRays;
            passData.Visible = vertices.Visible;
            passData.Splats = splats;
            passData.RayCount = paths.Count;
            passData.SampleIndex = sampleIndex;
            passData.Depth = depth;
            passData.Groups = GroupCount(paths.Count, GroupSizeX);
            passData.Scene = scene;

            builder.UseBuffer(vertices.SplatRays, AccessFlags.Read);
            builder.UseBuffer(vertices.Visible, AccessFlags.ReadWrite);
            builder.UseBuffer(splats, AccessFlags.ReadWrite);
            scene.Declare(builder); // the visibility test has to trace the scene

            // static so it cant grab variables from outside
            builder.SetRenderFunc(static (PassData data, ComputeGraphContext context) =>
            {
                var cmd = context.cmd;
                cmd.SetComputeIntParam(data.Shader, ShaderIDs.RayCountID, data.RayCount);
                cmd.SetComputeIntParam(data.Shader, ShaderIDs.SampleIndexID, (int)data.SampleIndex); // the bits arrive unchanged in the uint uniform
                cmd.SetComputeIntParam(data.Shader, ShaderIDs.DepthID, data.Depth);

                // two kernels because metal just drops one that traces then splats
                cmd.SetComputeBufferParam(data.Shader, data.VisibilityKernel, ShaderIDs.SplatRaysID, data.SplatRays);
                cmd.SetComputeBufferParam(data.Shader, data.VisibilityKernel, ShaderIDs.VisibleID, data.Visible);
                data.Scene.Bind(cmd, data.Shader, data.VisibilityKernel);
                cmd.DispatchCompute(data.Shader, data.VisibilityKernel, data.Groups, 1, 1);

                cmd.SetComputeBufferParam(data.Shader, data.SplatKernel, ShaderIDs.SplatRaysID, data.SplatRays);
                cmd.SetComputeBufferParam(data.Shader, data.SplatKernel, ShaderIDs.VisibleID, data.Visible);
                cmd.SetComputeBufferParam(data.Shader, data.SplatKernel, ShaderIDs.SplatsID, data.Splats);
                cmd.DispatchCompute(data.Shader, data.SplatKernel, data.Groups, 1, 1);
            });
        }
    }
}
