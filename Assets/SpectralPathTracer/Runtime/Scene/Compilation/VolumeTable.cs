using System.Collections.Generic;
using UnityEngine.Rendering.RenderGraphModule;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * Every fog volume in the scene, uploaded as one table.
     * </summary>
     */
    public class VolumeTable
    {
        #region Private Fields

        private readonly List<GpuVolume> _volumeData = new List<GpuVolume>();
        private readonly GrowableBuffer<GpuVolume> _volumes = new GrowableBuffer<GpuVolume>("PathTracerVolumes");

        #endregion

        #region Properties

        public int Count => _volumeData.Count;

        #endregion

        public void Clear()
        {
            _volumeData.Clear();
        }

        public void Add(FogVolume volume)
        {
            _volumeData.Add(volume.Volume);
        }

        public void Upload()
        {
            _volumes.Upload(_volumeData); // an empty table still gets one record so the buffer always binds
        }

        public BufferHandle Import(RenderGraph renderGraph)
        {
            return _volumes.Import(renderGraph);
        }

        public void Dispose()
        {
            _volumes.Dispose();
        }
    }
}
