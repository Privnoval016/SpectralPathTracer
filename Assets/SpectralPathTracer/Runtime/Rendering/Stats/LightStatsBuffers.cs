using UnityEngine.Rendering.RenderGraphModule;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * This frame's light path counts per depth and the throughput they carry there.
     * </summary>
     */
    public readonly struct LightStatsBuffers
    {
        #region Properties

        public BufferHandle Counts { get; } // the same layout as the camera's live path counts
        public BufferHandle Sums { get; } // three fixed point uints per depth, splatted like light

        #endregion

        public LightStatsBuffers(BufferHandle counts, BufferHandle sums)
        {
            Counts = counts;
            Sums = sums;
        }
    }
}
