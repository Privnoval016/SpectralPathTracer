using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.RenderGraphModule;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * The emitting shapes next-event estimation can pick a point on, uploaded as one table.
     * </summary>
     */
    public class LightTable
    {
        #region Private Fields

        private readonly List<GpuLight> _lightData = new List<GpuLight>();
        private readonly GrowableBuffer<GpuLight> _lights = new GrowableBuffer<GpuLight>("PathTracerLights");
        private readonly HashSet<TracedShape> _warned = new HashSet<TracedShape>(); // shapes already reported so a rebuild doesn't repeat it

        #endregion

        #region Properties

        public int Count => _lightData.Count;

        #endregion

        public void Clear()
        {
            _lightData.Clear();
        }

        /**
         * <summary>
         * Adds a shape to the table when it emits and its surface can be sampled evenly.
         * </summary>
         * <param name="shape">The shape.</param>
         * <param name="objectIndex">The shape's index in the object table.</param>
         * <param name="emits">Whether the shape's material entry gives off light.</param>
         * <returns>The shape's light index, or -1 when it isn't in the table.</returns>
         */
        public int Add(TracedShape shape, int objectIndex, bool emits)
        {
            if (!emits)
                return -1;

            if (!shape.TryGetLight(out GpuLight light, out string problem))
            {
                if (problem != null && _warned.Add(shape))
                    Debug.LogWarning(problem, shape);

                return -1;
            }

            light.ObjectIndex = objectIndex; // the shape doesn't know where it sits in the object table
            _lightData.Add(light);


            return _lightData.Count - 1;
        }

        public void Upload()
        {
            _lights.Upload(_lightData); // an empty table still gets one record so the buffer always binds
        }

        public BufferHandle Import(RenderGraph renderGraph)
        {
            return _lights.Import(renderGraph);
        }

        public void Dispose()
        {
            _lights.Dispose();
        }
    }
}
