using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.RenderGraphModule;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * Every convex shape's faces as planes (n, h) in the shape's local space, uploaded as one table.
     * </summary>
     */
    public class PlaneTable
    {
        #region Private Fields

        private readonly List<Vector4> _planeData = new List<Vector4>();
        private readonly GrowableBuffer<Vector4> _planes = new GrowableBuffer<Vector4>("PathTracerPlanes");

        #endregion

        public void Clear()
        {
            _planeData.Clear();
        }

        /**
         * <summary>
         * Adds a shape's planes to the table.
         * </summary>
         * <param name="shape">The shape.</param>
         * <param name="count">How many planes it added, 0 for shapes without faces.</param>
         * <returns>The shape's first plane.</returns>
         */
        public int Add(TracedShape shape, out int count)
        {
            int start = _planeData.Count;
            shape.AddPlanes(_planeData);
            count = _planeData.Count - start;


            return start;
        }

        public void Upload()
        {
            _planes.Upload(_planeData); // an empty table still gets one record so the buffer always binds
        }

        public BufferHandle Import(RenderGraph renderGraph)
        {
            return _planes.Import(renderGraph);
        }

        public void Dispose()
        {
            _planes.Dispose();
        }
    }
}
