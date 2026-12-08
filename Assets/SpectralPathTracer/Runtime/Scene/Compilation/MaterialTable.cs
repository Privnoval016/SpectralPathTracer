using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.RenderGraphModule;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * The scene's materials and the measured spectra they use, deduplicated by asset and uploaded as two tables.
     * </summary>
     */
    public class MaterialTable
    {
        #region Private Fields

        private readonly List<GpuMaterial> _materialData = new List<GpuMaterial>();

        /**
         * <summary>
         * Keyed by material asset, resolving to its index in the material table.
         * </summary>
         */
        private readonly Dictionary<SpectralMaterial, int> _materialIndices = new Dictionary<SpectralMaterial, int>();
        private int _defaultMaterialIndex = -1;

        private readonly GrowableBuffer<GpuMaterial> _materials = new GrowableBuffer<GpuMaterial>("PathTracerMaterials");
        private readonly SpectrumPool _spectra = new SpectrumPool();
        private readonly TextureTable _textures;

        private readonly SigmoidTable _sigmoidTable; // null when no table is assigned which leaves every spectrum black

        #endregion

        /**
         * <summary>
         * Initializes a new instance of the <see cref="MaterialTable"/> class.
         * </summary>
         * <param name="spectra">The table that turns RGB colors into spectra.</param>
         */
        public MaterialTable(SigmoidTable spectra)
        {
            _sigmoidTable = spectra;
            _textures = new TextureTable(spectra);
        }

        /**
         * <summary>
         * Empties the tables before a rebuild.
         * </summary>
         */
        public void Clear()
        {
            _materialData.Clear();
            _spectra.Clear();
            _textures.Clear();
            _materialIndices.Clear();
            _defaultMaterialIndex = -1;
        }

        /**
         * <summary>
         * The material entry a shape renders with which is its own entry if it has an emitter and otherwise its material's shared one.
         * </summary>
         * <param name="shape">The shape.</param>
         * <returns>The entry's index.</returns>
         */
        public int IndexFor(TracedShape shape)
        {
            return Emitter.On(shape) is Emitter emitter ? AddEmitterMaterial(shape.Material, emitter) : MaterialIndex(shape.Material);
        }

        /**
         * <summary>
         * A beam's own material entry that only its light uses.
         * </summary>
         * <param name="beam">The beam.</param>
         * <returns>The entry's index.</returns>
         */
        public int IndexFor(BeamEmitter beam)
        {
            return AddEmitterMaterial(null, beam.Emitter);
        }

        /**
         * <summary>
         * A material entry's emitted radiance at one wavelength, chosen the way EmissionSpectrum chooses on the GPU.
         * </summary>
         * <param name="index">The entry's index.</param>
         * <param name="lambda">The wavelength in nm.</param>
         * <param name="d65Scale">The factor that puts D65 at Y = 1.</param>
         * <returns>The emitted radiance.</returns>
         */
        public float EmissionAt(int index, int lambda, float d65Scale)
        {
            GpuMaterial material = _materialData[index];
            if (material.LineCount > 0)
                return _spectra.LinesAt(material, lambda);

            if (material.EmissionTable >= 0)
                return _spectra.TableAt(material.EmissionTable, lambda);

            // an RGB light's white is D65, with the fitted shape and its scale on top
            return SigmoidSpectrum.EvaluateScaled(material.EmissionSpectrum, lambda) * Cie.D65At(lambda) * d65Scale;
        }

        public bool HasLines(int index)
        {
            return _materialData[index].LineCount > 0;
        }

        public Vector3 EmissionOf(int index)
        {
            return _materialData[index].Emission; // every kind of light sets its RGB color
        }

        /**
         * <summary>
         * A material entry's lines, as (center, sigma, peak, 0).
         * </summary>
         * <param name="index">The entry's index.</param>
         * <returns>The entry's lines, empty if it has none.</returns>
         */
        public List<Vector4> LinesOf(int index)
        {
            GpuMaterial material = _materialData[index];
            return _spectra.LinesOf(material.LineStart, material.LineCount);
        }

        public void Upload()
        {
            // the material buffer needs to hold at least one record
            if (_materialData.Count == 0)
                MaterialIndex(null);

            _materials.Upload(_materialData);
            _spectra.Upload();
            _textures.Upload();
        }

        public BufferHandle ImportMaterials(RenderGraph renderGraph)
        {
            return _materials.Import(renderGraph);
        }

        public BufferHandle ImportSpectra(RenderGraph renderGraph)
        {
            return _spectra.ImportSpectra(renderGraph);
        }

        public BufferHandle ImportLines(RenderGraph renderGraph)
        {
            return _spectra.ImportLines(renderGraph);
        }

        public TextureHandle ImportTextureColors(RenderGraph renderGraph)
        {
            return _textures.ImportColors(renderGraph);
        }

        public TextureHandle ImportTextureCoefficients(RenderGraph renderGraph)
        {
            return _textures.ImportCoefficients(renderGraph);
        }

        public void Dispose()
        {
            _materials.Dispose();
            _spectra.Dispose();
            _textures.Dispose();
        }

        #region Helpers

        private int MaterialIndex(SpectralMaterial material)
        {
            if (material == null)
            {
                if (_defaultMaterialIndex < 0)
                    _defaultMaterialIndex = AddMaterial(SpectralMaterial.DefaultAlbedo, null, null, ResolvedEmission.None, Surface.Lambertian);

                return _defaultMaterialIndex;
            }

            if (!_materialIndices.TryGetValue(material, out int index))
            {
                index = AddMaterial(material.Albedo, material.ReflectanceSpectrum, material.AlbedoTexture, EmissionResolver.MaterialEmission(material), material.Scattering);
                _materialIndices.Add(material, index);
            }

            return index;
        }

        /**
         * <summary>
         * A shape's own material entry, with its emitter's light in place of the material's emission.
         * </summary>
         * <param name="material">The shape's material, or null for the default.</param>
         * <param name="emitter">The shape's emitter.</param>
         * <returns>The new entry's index.</returns>
         */
        private int AddEmitterMaterial(SpectralMaterial material, Emitter emitter)
        {
            ResolvedEmission emission = EmissionResolver.EmitterEmission(emitter);


            return material != null
                ? AddMaterial(material.Albedo, material.ReflectanceSpectrum, material.AlbedoTexture, emission, material.Scattering)
                : AddMaterial(SpectralMaterial.DefaultAlbedo, null, null, emission, Surface.Lambertian);
        }

        /**
         * <summary>
         * Adds one material entry from an albedo and an already resolved emission.
         * </summary>
         * <param name="albedo">The picker albedo, used when there is no measured reflectance.</param>
         * <param name="reflectance">A measured reflectance, or null.</param>
         * <param name="albedoTexture">An albedo texture, or null.</param>
         * <param name="emission">The emission's color, and its table or lines if it has them.</param>
         * <param name="surface">How the material scatters.</param>
         * <returns>The entry's index.</returns>
         */
        private int AddMaterial(Color albedo, MeasuredSpectrum reflectance, Texture2D albedoTexture, ResolvedEmission emission, Surface surface)
        {
            Color linearAlbedo = albedo.linear;
            var albedoRgb = new Vector3(linearAlbedo.r, linearAlbedo.g, linearAlbedo.b);

            // a measured spectrum replaces the picker color in both modes so RGB mode shows the same material
            if (reflectance != null)
                albedoRgb = reflectance.ReflectanceRgb();


            var entry = new GpuMaterial
            {
                AlbedoSpectrum = _sigmoidTable?.Reflectance(albedoRgb) ?? Vector4.zero,
                EmissionSpectrum = _sigmoidTable?.Unbounded(emission.Rgb) ?? Vector4.zero,
                Albedo = albedoRgb,
                Emission = emission.Rgb,

                ReflectanceTable = reflectance != null ? _spectra.AddSpectrumTable(reflectance.Resample()) : -1,
                EmissionTable = emission.Table != null ? _spectra.AddSpectrumTable(emission.Table) : -1,
                LineStart = _spectra.LineCount,
                LineCount = _spectra.AddLines(emission.Lines),
                AlbedoTexture = _textures.SliceOf(albedoTexture)
            };
            surface.Pack(ref entry, _spectra); // each surface writes its own BSDF so the table never asks which kind it is

            _materialData.Add(entry);
            return _materialData.Count - 1;
        }


        #endregion
    }
}
