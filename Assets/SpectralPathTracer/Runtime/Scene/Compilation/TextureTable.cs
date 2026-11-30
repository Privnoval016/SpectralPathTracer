using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * The scene's albedo textures as two arrays the GPU reads, linear colors for RGB mode and sigmoid coefficients for spectral mode.
     * </summary>
     */
    public class TextureTable
    {
        #region Constants

        private const int Size = (int)AlbedoTextures.Size;

        #endregion

        #region Private Fields

        private readonly SigmoidTable _sigmoidTable; // null when no table is assigned which leaves every spectrum black

        private readonly List<Texture2D> _textures = new List<Texture2D>(); // this build's textures, one slice each
        private readonly Dictionary<Texture2D, Baked> _baked = new Dictionary<Texture2D, Baked>();
        private readonly HashSet<Texture2D> _warned = new HashSet<Texture2D>();

        private Texture2DArray _colors;
        private Texture2DArray _coefficients;
        private RTHandle _colorsHandle;
        private RTHandle _coefficientsHandle;
        private string _uploaded; // which textures at which versions the arrays hold

        #endregion

        private class Baked
        {
            public uint UpdateCount;
            public Color[] Colors;
            public Color[] Coefficients;
        }

        /**
         * <summary>
         * Initializes a new instance of the <see cref="TextureTable"/> class.
         * </summary>
         * <param name="spectra">The table that turns RGB colors into spectra.</param>
         */
        public TextureTable(SigmoidTable spectra)
        {
            _sigmoidTable = spectra;
        }

        public void Clear()
        {
            _textures.Clear();
        }

        /**
         * <summary>
         * The slice a texture is stored in, baking it the first time it's seen or after it changed.
         * </summary>
         * <param name="texture">The albedo texture, or null.</param>
         * <returns>The slice, or -1 for no texture.</returns>
         */
        public int SliceOf(Texture2D texture)
        {
            if (texture == null)
                return -1;

            // the bake reads texels on the CPU, which an unreadable texture doesn't allow
            if (!texture.isReadable)
            {
                if (_warned.Add(texture))
                    Debug.LogWarning($"Path tracer: turn on Read/Write in {texture.name}'s import settings to use it as an albedo texture.");

                return -1;
            }

            if (!_baked.TryGetValue(texture, out Baked baked) || baked.UpdateCount != texture.updateCount)
                _baked[texture] = Bake(texture);

            int slice = _textures.IndexOf(texture);
            if (slice < 0)
            {
                _textures.Add(texture);
                slice = _textures.Count - 1;
            }


            return slice;
        }

        public void Upload()
        {
            // the arrays are rebuilt only when the set of textures or one of them changed
            string key = Key();
            if (key == _uploaded && _colors != null)
                return;

            Release();
            int slices = Mathf.Max(1, _textures.Count); // the shader needs a texture bound even when no material uses one
            _colors = new Texture2DArray(Size, Size, slices, TextureFormat.RGBAHalf, false, true) { name = "PathTracerAlbedoColors", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            _coefficients = new Texture2DArray(Size, Size, slices, TextureFormat.RGBAFloat, false, true) { name = "PathTracerAlbedoCoefficients", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point };

            for (int i = 0; i < _textures.Count; i++)
            {
                Baked baked = _baked[_textures[i]];
                _colors.SetPixels(baked.Colors, i);
                _coefficients.SetPixels(baked.Coefficients, i);
            }

            _colors.Apply(false);
            _coefficients.Apply(false);
            _colorsHandle = RTHandles.Alloc(_colors);
            _coefficientsHandle = RTHandles.Alloc(_coefficients);
            _uploaded = key;
        }

        public TextureHandle ImportColors(RenderGraph renderGraph)
        {
            return renderGraph.ImportTexture(_colorsHandle);
        }

        public TextureHandle ImportCoefficients(RenderGraph renderGraph)
        {
            return renderGraph.ImportTexture(_coefficientsHandle);
        }

        public void Dispose()
        {
            Release();
        }

        #region Helpers

        /**
         * <summary>
         * Resamples a texture to the GPU's size and fits a sigmoid spectrum to every texel.
         * </summary>
         * <param name="texture">The readable albedo texture.</param>
         * <returns>The texture's linear colors and coefficients.</returns>
         */
        private Baked Bake(Texture2D texture)
        {
            var baked = new Baked { UpdateCount = texture.updateCount, Colors = new Color[Size * Size], Coefficients = new Color[Size * Size] };
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    // sampled at texel centers, then decoded since the texture stores sRGB
                    Color linear = texture.GetPixelBilinear((x + 0.5f) / Size, (y + 0.5f) / Size).linear;
                    Vector4 coefficients = _sigmoidTable?.Reflectance(new Vector3(linear.r, linear.g, linear.b)) ?? Vector4.zero;

                    baked.Colors[y * Size + x] = linear;
                    baked.Coefficients[y * Size + x] = coefficients;
                }
            }


            return baked;
        }

        private string Key()
        {
            var key = new StringBuilder();
            foreach (Texture2D texture in _textures)
                key.Append(texture.GetEntityId().ToString()).Append(':').Append(_baked[texture].UpdateCount).Append(';');


            return key.ToString();
        }

        private void Release()
        {
            _colorsHandle?.Release();
            _coefficientsHandle?.Release();
            _colorsHandle = null;
            _coefficientsHandle = null;

            // the arrays are runtime objects, so they're destroyed by hand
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
