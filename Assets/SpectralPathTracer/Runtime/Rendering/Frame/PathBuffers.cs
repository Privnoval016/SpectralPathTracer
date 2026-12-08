using Unity.Collections.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.Rendering.RenderGraphModule;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * Buffers that carry one wave of paths through the bounce loop.
     * </summary>
     */
    public readonly struct PathBuffers
    {
        #region Constants

        private const int CounterCount = 3; // queues A, B and the shadow queue
        private const int ArgsCount = 7; // the bounce's three group counts, the shadow dispatch's three and the shadow count

        #endregion

        #region Properties

        public BufferHandle Rays { get; }
        public BufferHandle Hits { get; }
        public BufferHandle Paths { get; }

        /**
         * <summary>
         * The first pixel this wave covers, where slot i is pixel WaveStart + i.
         * </summary>
         */
        public int WaveStart { get; }

        public int Count { get; }

        // live path slots, their counts and the next dispatch size
        public BufferHandle QueueA { get; }
        public BufferHandle QueueB { get; }
        public BufferHandle Counters { get; }
        public BufferHandle Args { get; }

        // shadow rays for next-event estimation and the slots that sent one this bounce
        public BufferHandle ShadowRays { get; }
        public BufferHandle ShadowQueue { get; }

        #endregion

        public PathBuffers(BufferHandle rays, BufferHandle hits, BufferHandle paths, int waveStart, int count, BufferHandle queueA, BufferHandle queueB, BufferHandle counters, BufferHandle args, BufferHandle shadowRays, BufferHandle shadowQueue)
        {
            Rays = rays;
            Hits = hits;
            Paths = paths;
            WaveStart = waveStart;
            Count = count;
            QueueA = queueA;
            QueueB = queueB;
            Counters = counters;
            Args = args;
            ShadowRays = shadowRays;
            ShadowQueue = shadowQueue;
        }

        /**
         * <summary>
         * Creates one wave's rays, hits, path states, queues, counters and dispatch arguments for this frame's graph.
         * </summary>
         * <param name="renderGraph">The render graph recording this frame.</param>
         * <param name="waveStart">The first pixel the wave covers.</param>
         * <param name="count">How many path slots the wave holds.</param>
         * <returns>The wave's buffers.</returns>
         */
        public static PathBuffers Create(RenderGraph renderGraph, int waveStart, int count)
        {
            var desc = new BufferDesc(count, UnsafeUtility.SizeOf<GpuRay>(), GraphicsBuffer.Target.Structured) { name = "PathTracerRays" };
            BufferHandle rays = renderGraph.CreateBuffer(desc);

            var hitDesc = new BufferDesc(count, UnsafeUtility.SizeOf<GpuHit>(), GraphicsBuffer.Target.Structured) { name = "PathTracerHits" };
            BufferHandle hits = renderGraph.CreateBuffer(hitDesc);

            var pathDesc = new BufferDesc(count, UnsafeUtility.SizeOf<GpuPathState>(), GraphicsBuffer.Target.Structured) { name = "PathTracerPaths" };
            BufferHandle paths = renderGraph.CreateBuffer(pathDesc);

            var queueDesc = new BufferDesc(count, sizeof(uint), GraphicsBuffer.Target.Structured) { name = "PathTracerQueueA" };
            BufferHandle queueA = renderGraph.CreateBuffer(queueDesc);
            queueDesc.name = "PathTracerQueueB";
            BufferHandle queueB = renderGraph.CreateBuffer(queueDesc);

            var shadowDesc = new BufferDesc(count, UnsafeUtility.SizeOf<GpuShadowRay>(), GraphicsBuffer.Target.Structured) { name = "PathTracerShadowRays" };
            BufferHandle shadowRays = renderGraph.CreateBuffer(shadowDesc);
            queueDesc.name = "PathTracerShadowQueue";
            BufferHandle shadowQueue = renderGraph.CreateBuffer(queueDesc);

            // raw buffers since DX12 won't take indirect args or atomics from structured ones
            var counterDesc = new BufferDesc(CounterCount, sizeof(uint), GraphicsBuffer.Target.Raw) { name = "PathTracerQueueCounters" };
            BufferHandle counters = renderGraph.CreateBuffer(counterDesc);
            var argsDesc = new BufferDesc(ArgsCount, sizeof(uint), GraphicsBuffer.Target.IndirectArguments | GraphicsBuffer.Target.Raw) { name = "PathTracerDispatchArgs" };
            BufferHandle args = renderGraph.CreateBuffer(argsDesc);


            return new PathBuffers(rays, hits, paths, waveStart, count, queueA, queueB, counters, args, shadowRays, shadowQueue);
        }

        // queues keep alternating between bounces in and out so read and write stay separate always
        
        /**
         * <summary>
         * The queue a bounce reads which is A on even depths and B on odd ones.
         * </summary>
         * <param name="depth">The bounce depth.</param>
         * <returns>The queue of live paths at that depth.</returns>
         */
        public WorkQueue QueueIn(int depth) => depth % 2 == 0 ? new WorkQueue(QueueA, (int)QueueOffsets.QueueA) : new WorkQueue(QueueB, (int)QueueOffsets.QueueB);

        /**
         * <summary>
         * The queue a bounce appends to which is B on even depths and A on odd ones.
         * </summary>
         * <param name="depth">The bounce depth.</param>
         * <returns>The queue for the next depth.</returns>
         */
        public WorkQueue QueueOut(int depth) => QueueIn(depth + 1);
    }
}