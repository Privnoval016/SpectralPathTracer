using UnityEngine;
using UnityEngine.Rendering.RenderGraphModule;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * Per-pixel light that light paths add from any thread, as fixed point uints emptied every frame.
     * </summary>
     */
    public class SplatBuffer
    {
        #region Private Fields

        private GraphicsBuffer _splats;

        #endregion

        /**
         * <summary>
         * Makes sure there are three uints per pixel, reallocating when the render size changes.
         * </summary>
         * <param name="renderSize">The size to render at this frame.</param>
         */
        public void Ensure(Vector2Int renderSize)
        {
            int count = renderSize.x * renderSize.y * 3;
            if (_splats != null && _splats.count == count)
                return;

            _splats?.Release();
            _splats = new GraphicsBuffer(GraphicsBuffer.Target.Raw, count, sizeof(uint)) { name = "PathTracerSplats" };


            _splats.SetData(new uint[count]); // new buffers hold garbage the fold would add
        }

        /**
         * <summary>
         * Imports the splats into this frame's render graph.
         * </summary>
         * <param name="renderGraph">The render graph recording this frame.</param>
         * <returns>The splats' handle for this frame.</returns>
         */
        public BufferHandle Import(RenderGraph renderGraph)
        {
            return renderGraph.ImportBuffer(_splats);
        }

        public void Dispose()
        {
            _splats?.Release();
            _splats = null;
        }
    }
}
