using System.Collections.Generic;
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

        // where next-event estimation aims, brighter texels picked more
        private readonly List<float> _rowCdfs = new List<float>(); // each row's cdf over its texels, width + 1 values a row
        private readonly List<float> _columnCdf = new List<float>(); // the cdf over rows, height + 1 values
        private readonly GrowableBuffer<float> _rows = new GrowableBuffer<float>("PathTracerEnvironmentRows");
        private readonly GrowableBuffer<float> _columns = new GrowableBuffer<float>("PathTracerEnvironmentColumn");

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
        public BufferHandle ImportRows(RenderGraph renderGraph) => _rows.Import(renderGraph);
        public BufferHandle ImportColumn(RenderGraph renderGraph) => _columns.Import(renderGraph);

        public void Dispose()
        {
            Release();
            _rows.Dispose();
            _columns.Dispose();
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
            BuildDistribution(texels, width, height);
            _colors = new Texture2D(width, height, TextureFormat.RGBAHalf, false, true) { name = "PathTracerEnvironmentColors", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            _coefficients = new Texture2D(width, height, TextureFormat.RGBAFloat, false, true) { name = "PathTracerEnvironmentCoefficients", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point };
            _colors.SetPixels(texels);
            _coefficients.SetPixels(coefficients);
            Upload();
        }

        /**
         * <summary>
         * Builds the tables that pick a texel by its brightness times the sphere area it covers.
         * </summary>
         * <param name="texels">The photo's linear colors, bottom row first.</param>
         * <param name="width">Texels per row.</param>
         * <param name="height">Rows.</param>
         */
        private void BuildDistribution(Color[] texels, int width, int height)
        {
            _rowCdfs.Clear();
            _columnCdf.Clear();
            _columnCdf.Add(0f);

            double total = 0.0;
            for (int y = 0; y < height; y++)
            {
                // a row near a pole covers less of the sphere, the same sin as the mean
                float rowArea = Mathf.Sin(Mathf.PI * (y + 0.5f) / height);
                double rowSum = 0.0;
                int start = _rowCdfs.Count;
                _rowCdfs.Add(0f);
                for (int x = 0; x < width; x++)
                {
                    Color texel = texels[y * width + x];
                    rowSum += (0.2126f * texel.r + 0.7152f * texel.g + 0.0722f * texel.b) * rowArea; // luminance, so the eye's brightest parts get the most samples
                    _rowCdfs.Add((float)rowSum);
                }

                // normalize the row, and a black row picks evenly so it still sums to 1
                for (int x = 1; x <= width; x++)
                    _rowCdfs[start + x] = rowSum > 0.0 ? (float)(_rowCdfs[start + x] / rowSum) : (float)x / width;

                total += rowSum;
                _columnCdf.Add((float)total);
            }

            for (int y = 1; y <= height; y++)
                _columnCdf[y] = total > 0.0 ? (float)(_columnCdf[y] / total) : (float)y / height;

            _rows.Upload(_rowCdfs);
            _columns.Upload(_columnCdf);
        }

        private void BakeBlack()
        {
            // one black texel so the shaders always have something bound
            Mean = Color.black;
            _colors = new Texture2D(1, 1, TextureFormat.RGBAHalf, false, true) { name = "PathTracerEnvironmentColors" };
            _coefficients = new Texture2D(1, 1, TextureFormat.RGBAFloat, false, true) { name = "PathTracerEnvironmentCoefficients" };
            _colors.SetPixel(0, 0, Color.clear);
            _coefficients.SetPixel(0, 0, Color.clear);
            BuildDistribution(new[] { Color.black }, 1, 1);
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
