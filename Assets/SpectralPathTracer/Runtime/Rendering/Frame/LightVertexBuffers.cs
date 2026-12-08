using Unity.Collections.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.Rendering.RenderGraphModule;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * Every light path's stored vertices in a wave and how many each one reached.
     * </summary>
     */
    public readonly struct LightVertexBuffers
    {
        #region Properties

        public BufferHandle Vertices { get; } // slot i's vertices sit at i * MaxLightVertices
        public BufferHandle Counts { get; }

        #endregion

        public LightVertexBuffers(BufferHandle vertices, BufferHandle counts)
        {
            Vertices = vertices;
            Counts = counts;
        }

        /**
         * <summary>
         * Creates room for every slot's vertices in this frame's graph.
         * </summary>
         * <param name="renderGraph">The render graph recording this frame.</param>
         * <param name="count">How many path slots the wave holds.</param>
         * <param name="maxVertices">How many vertices each light path stores at most.</param>
         * <returns>The wave's vertex buffers.</returns>
         */
        public static LightVertexBuffers Create(RenderGraph renderGraph, int count, int maxVertices)
        {
            var vertexDesc = new BufferDesc(count * maxVertices, UnsafeUtility.SizeOf<GpuLightVertex>(), GraphicsBuffer.Target.Structured) { name = "PathTracerLightVertices" };
            BufferHandle vertices = renderGraph.CreateBuffer(vertexDesc);

            var countDesc = new BufferDesc(count, sizeof(uint), GraphicsBuffer.Target.Structured) { name = "PathTracerLightVertexCounts" };
            BufferHandle counts = renderGraph.CreateBuffer(countDesc);


            return new LightVertexBuffers(vertices, counts);
        }
    }
}
