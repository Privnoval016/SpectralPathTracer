using System.Collections.Generic;
using UnityEngine.Rendering.RenderGraphModule;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * Turns the registered scene objects into GPU buffers, rebuilding on scene changes, and picks the sky.
     * </summary>
     */
    public class SceneCompiler
    {
        #region Private Fields

        private readonly List<GpuObject> _objectData = new List<GpuObject>();
        private readonly GrowableBuffer<GpuObject> _objects = new GrowableBuffer<GpuObject>("PathTracerObjects");

        private readonly SceneChanges _changes = new SceneChanges();
        private readonly MaterialTable _materials;
        private readonly WavelengthTable _wavelengths = new WavelengthTable();
        private readonly LightTable _lights = new LightTable();
        private readonly PlaneTable _planes = new PlaneTable();
        private readonly VolumeTable _volumes = new VolumeTable();
        private readonly MeshTable _meshes = new MeshTable();
        private readonly List<int> _beamMaterials = new List<int>(); // beams' emission for the wavelength distribution

        #endregion

        #region Properties

        public int ObjectCount { get; private set; }
        public SceneSky Sky { get; }
        public float LightPower => _lights.TotalPower;
        public float EnvironmentPick => Sky.Environment.On && Sky.EnvironmentStrength > 0f ? (_lights.Count > 0 ? 0.5f : 1f) : 0f; // the sky photo's share of next-event picks, half when lamps share it

        #endregion

        /**
         * <summary>
         * Initializes a new instance of the <see cref="SceneCompiler"/> class.
         * </summary>
         * <param name="spectra">The table that turns RGB colors into spectra.</param>
         */
        public SceneCompiler(SigmoidTable spectra)
        {
            _materials = new MaterialTable(spectra);
            Sky = new SceneSky(spectra);
        }

        /**
         * <summary>
         * Picks the sky, then rebuilds and uploads the scene buffers if anything changed since the last build.
         * </summary>
         * <param name="lightShare">How much of the wavelength distribution follows the scene's lights.</param>
         * <param name="changed">True if the sky, the scene or the light share changed this frame.</param>
         * <returns>False if more than one Sky is enabled.</returns>
         */
        public bool TryUpdate(float lightShare, out bool changed)
        {
            changed = false;
            if (!Sky.TryUpdate(out bool skyChanged))
                return false;

            bool sceneChanged = !_objects.IsCreated || _changes.HasChanged();
            if (sceneChanged)
            {
                Rebuild();
                _objects.Upload(_objectData);
                _materials.Upload();
                _lights.Upload();
                _planes.Upload();
                _volumes.Upload();
                _meshes.Upload();
                _changes.Remember();
            }

            // the distribution follows the lights and the sky so rebuild it when either changes, or the share does
            bool distributionChanged = _wavelengths.Update(sceneChanged || skyChanged, lightShare, _objectData, _beamMaterials, _materials, Sky);

            changed = skyChanged || sceneChanged || distributionChanged;
            return true;
        }

        /**
         * <summary>
         * Imports the scene buffers into this frame's render graph.
         * </summary>
         * <param name="renderGraph">The render graph recording this frame.</param>
         * <returns>The scene buffers for this frame.</returns>
         */
        public SceneBuffers Import(RenderGraph renderGraph)
        {
            return new SceneBuffers(_objects.Import(renderGraph), _materials.ImportMaterials(renderGraph), _materials.ImportSpectra(renderGraph), _materials.ImportLines(renderGraph), _wavelengths.Import(renderGraph), _materials.ImportTextureColors(renderGraph), _materials.ImportTextureCoefficients(renderGraph), ObjectCount, _lights.Import(renderGraph), _lights.Count, _lights.ImportAlias(renderGraph), _planes.Import(renderGraph), _volumes.Import(renderGraph), _volumes.Count, _meshes.ImportNodes(renderGraph), _meshes.ImportTriangles(renderGraph), _meshes.ImportPositions(renderGraph), _meshes.ImportNormals(renderGraph), Sky.Environment.ImportColors(renderGraph), Sky.Environment.ImportCoefficients(renderGraph), Sky.Environment.ImportRows(renderGraph), Sky.Environment.ImportColumn(renderGraph));
        }


        public void Dispose()
        {
            _objects.Dispose();
            _materials.Dispose();
            _wavelengths.Dispose();
            _lights.Dispose();
            _planes.Dispose();
            _volumes.Dispose();
            _meshes.Dispose();
            Sky.Environment.Dispose();
        }

        #region Helpers

        private void Rebuild()
        {
            _objectData.Clear();
            _materials.Clear();
            _lights.Clear();
            _planes.Clear();
            _volumes.Clear();
            _meshes.Clear();
            _beamMaterials.Clear();

            IReadOnlyList<TracedShape> shapes = TracedRegistry.Shapes;
            for (int i = 0; i < shapes.Count; i++)
            {
                TracedShape shape = shapes[i];
                int materialIndex = _materials.IndexFor(shape); // once since a shape with an emitter adds its own entry
                int planeStart = _planes.Add(shape, out int planeCount);

                // each shape hands over its own matrices so every record gets filled the same way
                var gpuObject = new GpuObject
                {
                    Quadric = shape.WorldQuadric,
                    WorldToLocal = shape.WorldToShape,
                    Type = (int)shape.Type,
                    MaterialIndex = materialIndex,
                    LightId = _lights.Add(shape, i, materialIndex, _materials.EmissionOf(materialIndex)),
                    UvMapping = (int)shape.Uv,
                    PlaneStart = planeStart,
                    PlaneCount = planeCount,
                    MeshNodeStart = shape.AddMesh(_meshes)
                };
                _objectData.Add(gpuObject);
            }

            ObjectCount = _objectData.Count;

            // beams light the scene without being objects in it
            IReadOnlyList<BeamEmitter> beams = TracedRegistry.Beams;
            for (int i = 0; i < beams.Count; i++)
            {
                int materialIndex = _materials.IndexFor(beams[i]);
                _lights.Add(beams[i], materialIndex, _materials.EmissionOf(materialIndex));
                _beamMaterials.Add(materialIndex);
            }

            // fog fills space but a ray can't hit it
            IReadOnlyList<FogVolume> volumes = TracedRegistry.Volumes;
            for (int i = 0; i < volumes.Count; i++)
                _volumes.Add(volumes[i]);
        }

        #endregion
    }
}
