using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * A 360 degree HDR photo baked into per-texel colors and unbounded spectra for the sky.
     * </summary>
     */
    public class EnvironmentMap
    {
        #region Private Fields

        private readonly SigmoidTable _sigmoidTable; // null when no table is assigned, which makes every spectrum black

        private Texture2D _source;
        private uint _sourceUpdateCount;
        private bool _warned;

        private Texture2D _colors;
        private Texture2D _coefficients;
        private RTHandle _colorsHandle;
        private RTHandle _coefficientsHandle;

        #endregion

        #region Properties

        public bool On => _source != null; // whether a photo is baked in
        public Color Mean { get; private set; } // the photo's average color over the sphere

        #endregion

        /**
         * <summary>
         * Initializes a new instance of the <see cref="EnvironmentMap"/> class.
         * </summary>
         * <param name="sigmoidTable">The table that turns RGB colors into spectra.</param>
         */
        public EnvironmentMap(SigmoidTable sigmoidTable)
        {
            _sigmoidTable = sigmoidTable;
        }

        /**
         * <summary>
         * Bakes the photo if it's new or was edited, or clears the map when there's none.
         * </summary>
         * <param name="source">The sky's photo, or null.</param>
         * <returns>True if the map changed.</returns>
         */
        public bool Update(Texture2D source)
        {
            // the bake reads texels on the cpu and an unreadable photo won't allow that
            if (source != null && !source.isReadable)
            {
                if (!_warned)
                    Debug.LogWarning($"Path tracer: turn on Read/Write in {source.name}'s import settings to use it as the sky.");

                _warned = true;
                source = null;
            }

            bool same = source == _source && (source == null || source.updateCount == _sourceUpdateCount);
            if (same && _colors != null)
                return false;

            _source = source;
            _sourceUpdateCount = source != null ? source.updateCount : 0u;
            Release();
            if (source != null)
                Bake(source);
            else
                BakeBlack();


            return true;
        }

        public TextureHandle ImportColors(RenderGraph renderGraph) => renderGraph.ImportTexture(_colorsHandle);
        public TextureHandle ImportCoefficients(RenderGraph renderGraph) => renderGraph.ImportTexture(_coefficientsHandle);

        public void Dispose()
        {
            Release();
        }

        #region Helpers

        /**
         * <summary>
         * Fits every texel's unbounded spectrum and averages the photo over the sphere.
         * </summary>
         * <param name="source">The photo, an equirectangular HDR image.</param>
         */
        private void Bake(Texture2D source)
        {
            int width = source.width;
            int height = source.height;
            Color[] texels = source.GetPixels(); // hdr photos are already linear
            var coefficients = new Color[texels.Length];

            Color sum = Color.clear;
            float weight = 0f;
            for (int y = 0; y < height; y++)
            {
                // rows near the poles cover less of the sphere so they count less
                float rowWeight = Mathf.Sin(Mathf.PI * (y + 0.5f) / height);
                for (int x = 0; x < width; x++)
                {
                    Color texel = texels[y * width + x];
                    coefficients[y * width + x] = _sigmoidTable?.Unbounded(new Vector3(texel.r, texel.g, texel.b)) ?? Vector4.zero;
                    sum += texel * rowWeight;
                    weight += rowWeight;
                }
            }

            Mean = weight > 0f ? sum / weight : Color.black;
            _colors = new Texture2D(width, height, TextureFormat.RGBAHalf, false, true) { name = "PathTracerEnvironmentColors", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            _coefficients = new Texture2D(width, height, TextureFormat.RGBAFloat, false, true) { name = "PathTracerEnvironmentCoefficients", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point };
            _colors.SetPixels(texels);
            _coefficients.SetPixels(coefficients);
            Upload();
        }

        private void BakeBlack()
        {
            // one black texel so the shaders always have something bound
            Mean = Color.black;
            _colors = new Texture2D(1, 1, TextureFormat.RGBAHalf, false, true) { name = "PathTracerEnvironmentColors" };
            _coefficients = new Texture2D(1, 1, TextureFormat.RGBAFloat, false, true) { name = "PathTracerEnvironmentCoefficients" };
            _colors.SetPixel(0, 0, Color.clear);
            _coefficients.SetPixel(0, 0, Color.clear);
            Upload();
        }

        private void Upload()
        {
            _colors.Apply(false);
            _coefficients.Apply(false);
            _colorsHandle = RTHandles.Alloc(_colors);
            _coefficientsHandle = RTHandles.Alloc(_coefficients);
        }

        private void Release()
        {
            _colorsHandle?.Release();
            _coefficientsHandle?.Release();
            _colorsHandle = null;
            _coefficientsHandle = null;

            if (_colors != null)
                Object.DestroyImmediate(_colors);
            if (_coefficients != null)
                Object.DestroyImmediate(_coefficients);
            _colors = null;
            _coefficients = null;
        }

        #endregion
    }
}
