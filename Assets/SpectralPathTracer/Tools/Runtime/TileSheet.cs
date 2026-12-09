using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * A grid of captured frames shrunk into tiles, each with a pixel-font label, saved as one PNG.
     * </summary>
     */
    public class TileSheet
    {
        #region Constants

        private const int GlyphScale = 2; // sheet pixels per font pixel
        private const int LabelMargin = 4; // sheet pixels between a label and its tile's corner

        #endregion

        #region Private Fields

        // 3 by 5 glyphs, one string per row from the top, # for a lit pixel
        private static readonly Dictionary<char, string[]> Glyphs = new Dictionary<char, string[]>
        {
            { '0', new[] { "###", "#.#", "#.#", "#.#", "###" } },
            { '1', new[] { ".#.", "##.", ".#.", ".#.", "###" } },
            { '2', new[] { "###", "..#", "###", "#..", "###" } },
            { '3', new[] { "###", "..#", ".##", "..#", "###" } },
            { '4', new[] { "#.#", "#.#", "###", "..#", "..#" } },
            { '5', new[] { "###", "#..", "###", "..#", "###" } },
            { '6', new[] { "###", "#..", "###", "#.#", "###" } },
            { '7', new[] { "###", "..#", "..#", ".#.", ".#." } },
            { '8', new[] { "###", "#.#", "###", "#.#", "###" } },
            { '9', new[] { "###", "#.#", "###", "..#", "###" } },
            { 'n', new[] { "...", "##.", "#.#", "#.#", "#.#" } },
            { 'm', new[] { "...", "###", "###", "#.#", "#.#" } },
            { 's', new[] { "...", "###", "##.", "..#", "###" } },
            { 't', new[] { ".#.", "###", ".#.", ".#.", ".##" } },
            { 'w', new[] { "...", "#.#", "#.#", "###", "###" } },
            { ' ', new[] { "...", "...", "...", "...", "..." } }
        };

        private readonly int _columns;
        private readonly int _rows;

        private Color32[] _sheet;
        private Vector2Int _sheetSize;
        private Vector2Int _tileSize;

        #endregion

        public TileSheet(int columns, int rows)
        {
            _columns = columns;
            _rows = rows;
        }

        /**
         * <summary>
         * Sizes the sheet to one capture on its first tile so the grid exactly fills a frame.
         * </summary>
         * <param name="size">The capture's size in pixels.</param>
         */
        public void Prepare(Vector2Int size)
        {
            if (_sheet != null)
                return;

            _sheetSize = size;
            _tileSize = new Vector2Int(size.x / _columns, size.y / _rows);
            _sheet = new Color32[size.x * size.y];

            // empty cells stay opaque black
            for (int i = 0; i < _sheet.Length; i++)
                _sheet[i] = new Color32(0, 0, 0, 255);
        }

        /**
         * <summary>
         * Averages each block of capture pixels into one tile pixel so a full frame shrinks into its cell of the grid.
         * </summary>
         * <param name="pixels">The capture, bottom row first.</param>
         * <param name="size">The capture's size in pixels.</param>
         * <param name="tile">The tile's index, 0 for the top left.</param>
         */
        public void PlaceTile(Color32[] pixels, Vector2Int size, int tile)
        {
            int blockX = size.x / _tileSize.x; // capture pixels per tile pixel across, 4 at 1920 by 1080
            int blockY = size.y / _tileSize.y;
            int count = blockX * blockY;

            // the grid fills from the top left, while pixel rows count from the bottom
            int originX = (tile % _columns) * _tileSize.x;
            int originY = (_rows - 1 - tile / _columns) * _tileSize.y;

            for (int y = 0; y < _tileSize.y; y++)
            {
                for (int x = 0; x < _tileSize.x; x++)
                {
                    // a box filter takes the plain average of the block which keeps the tile's brightness honest
                    int r = 0, g = 0, b = 0;
                    for (int by = 0; by < blockY; by++)
                    {
                        for (int bx = 0; bx < blockX; bx++)
                        {
                            Color32 pixel = pixels[(y * blockY + by) * size.x + x * blockX + bx];
                            r += pixel.r;
                            g += pixel.g;
                            b += pixel.b;
                        }
                    }

                    _sheet[(originY + y) * _sheetSize.x + originX + x] = new Color32((byte)(r / count), (byte)(g / count), (byte)(b / count), 255);
                }
            }
        }

        /**
         * <summary>
         * Stamps a label into a tile's top left corner, white with a black outline.
         * </summary>
         * <param name="text">The label, drawn from the glyph table.</param>
         * <param name="tile">The tile's index, 0 for the top left.</param>
         */
        public void DrawLabel(string text, int tile)
        {
            int left = (tile % _columns) * _tileSize.x + LabelMargin;
            int top = (_rows - tile / _columns) * _tileSize.y - 1 - LabelMargin; // the tile's top row, counted from the bottom

            // a black copy grown by one pixel first so the white text reads on bright and dark tiles alike
            DrawText(text, left, top, 1, new Color32(0, 0, 0, 255));
            DrawText(text, left, top, 0, new Color32(255, 255, 255, 255));
        }

        /**
         * <summary>
         * Saves the sheet as a PNG.
         * </summary>
         * <param name="folder">The folder to save into.</param>
         * <param name="name">The file's name without its extension.</param>
         * <returns>The saved file's path.</returns>
         */
        public string Write(string folder, string name)
        {
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, $"{name}.png");

            byte[] png = ImageConversion.EncodeArrayToPNG(_sheet, GraphicsFormat.R8G8B8A8_SRGB, (uint)_sheetSize.x, (uint)_sheetSize.y);
            File.WriteAllBytes(path, png);


            return path;
        }

        #region Helpers
        private void DrawText(string text, int left, int top, int grow, Color32 color)
        {
            for (int i = 0; i < text.Length; i++)
            {
                if (!Glyphs.TryGetValue(text[i], out string[] glyph))
                    continue;

                int glyphLeft = left + i * 4 * GlyphScale; // 3 font pixels wide plus 1 of spacing
                for (int row = 0; row < glyph.Length; row++)
                {
                    for (int column = 0; column < glyph[row].Length; column++)
                    {
                        if (glyph[row][column] == '#')
                            FillBlock(glyphLeft + column * GlyphScale - grow, top - (row + 1) * GlyphScale + 1 - grow, GlyphScale + 2 * grow, color);
                    }
                }
            }
        }

        private void FillBlock(int left, int bottom, int size, Color32 color)
        {
            for (int y = bottom; y < bottom + size; y++)
            {
                for (int x = left; x < left + size; x++)
                {
                    if (x >= 0 && y >= 0 && x < _sheetSize.x && y < _sheetSize.y)
                        _sheet[y * _sheetSize.x + x] = color;
                }
            }
        }

        #endregion
    }
}
