using System.Collections.Generic;
using UnityEngine.Rendering.RenderGraphModule;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * Picks one of N choices in constant time with Vose's alias method.
     * </summary>
     */
    public class AliasTable
    {
        #region Private Fields

        private readonly List<GpuAliasEntry> _entries = new List<GpuAliasEntry>();
        private readonly GrowableBuffer<GpuAliasEntry> _buffer;

        #endregion

        public AliasTable(string name)
        {
            _buffer = new GrowableBuffer<GpuAliasEntry>(name);
        }

        /**
         * <summary>
         * Splits the probabilities into N columns of equal height with at most two choices in each.
         * </summary>
         * <param name="probabilities">Each choice's probability, summing to 1.</param>
         */
        public void Build(List<float> probabilities)
        {
            int count = probabilities.Count;
            var heights = new float[count];
            var small = new Stack<int>();
            var large = new Stack<int>();

            _entries.Clear();
            for (int i = 0; i < count; i++)
            {
                heights[i] = probabilities[i] * count; // the average column is then exactly 1 high
                _entries.Add(new GpuAliasEntry { Threshold = 1f, Alias = i });
                (heights[i] < 1f ? small : large).Push(i);
            }

            // every step finishes one short column by topping it up from a tall one
            while (small.Count > 0 && large.Count > 0)
            {
                int shortColumn = small.Pop();
                int tallColumn = large.Pop();
                _entries[shortColumn] = new GpuAliasEntry { Threshold = heights[shortColumn], Alias = tallColumn };

                heights[tallColumn] -= 1f - heights[shortColumn]; // it gives exactly the empty space on top
                (heights[tallColumn] < 1f ? small : large).Push(tallColumn);
            }

            // what's left is 1 up to rounding so it keeps its whole column
        }

        public void Upload()
        {
            _buffer.Upload(_entries);
        }

        public BufferHandle Import(RenderGraph renderGraph)
        {
            return _buffer.Import(renderGraph);
        }

        public void Dispose()
        {
            _buffer.Dispose();
        }
    }
}
