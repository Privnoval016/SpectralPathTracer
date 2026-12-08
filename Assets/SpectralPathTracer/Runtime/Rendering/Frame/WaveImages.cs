using UnityEngine.Rendering.RenderGraphModule;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * The running sums and splat buffers of the images a frame draws, the second pair only in split screen.
     * </summary>
     */
    public readonly struct WaveImages
    {
        #region Properties

        public BufferHandle Accumulation { get; }
        public BufferHandle SpectralAccumulation { get; } // the first sums again without split screen
        public BufferHandle Splats { get; }
        public BufferHandle SpectralSplats { get; } // the first splats again without split screen

        #endregion

        public WaveImages(BufferHandle accumulation, BufferHandle spectralAccumulation, BufferHandle splats, BufferHandle spectralSplats)
        {
            Accumulation = accumulation;
            SpectralAccumulation = spectralAccumulation;
            Splats = splats;
            SpectralSplats = spectralSplats;
        }
    }
}
