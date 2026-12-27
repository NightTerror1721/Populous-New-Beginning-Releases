using System;
using UnityEngine;

namespace Populous.Presentation.Appearance
{
    /// <summary>Cuts a sheet texture into cell sprites (at load), and the one placeholder sprite for missing art.</summary>
    public static class SpriteSheets
    {
        /// <summary>Pixels per world unit of every person sprite: a 96-pixel cell is one unit before the look's scale.</summary>
        public const float PixelsPerUnit = 96f;

        private static Sprite _placeholder;

        /// <summary>
        /// The cells of <paramref name="texture"/>, row-major from the top row. False when the texture is not a whole number
        /// of cells, or the cell or pivot do not fit.
        /// </summary>
        public static bool TryCut(Texture2D texture, int cellWidth, int cellHeight, int pivotX, int pivotY, out Sprite[] cells)
        {
            cells = null;
            if (texture == null || cellWidth < 1 || cellHeight < 1 || texture.width % cellWidth != 0
                || texture.height % cellHeight != 0 || pivotX < 0 || pivotX > cellWidth || pivotY < 0 || pivotY > cellHeight)
            {
                return false;
            }

            int columns = texture.width / cellWidth;
            int rows = texture.height / cellHeight;
            var pivot = new Vector2(pivotX / (float)cellWidth, 1f - (pivotY / (float)cellHeight));
            cells = new Sprite[columns * rows];
            for (int row = 0; row < rows; row++)
            {
                for (int column = 0; column < columns; column++)
                {
                    var rect = new Rect(column * cellWidth, texture.height - ((row + 1) * cellHeight), cellWidth, cellHeight);
                    Sprite sprite = Sprite.Create(texture, rect, pivot, PixelsPerUnit, 0, SpriteMeshType.FullRect);
                    sprite.name = texture.name + "_" + row + "_" + column;
                    cells[(row * columns) + column] = sprite;
                }
            }

            return true;
        }

        /// <summary>A small magenta figure shown where art is missing (created once).</summary>
        public static Sprite Placeholder
        {
            get
            {
                if (_placeholder != null)
                {
                    return _placeholder;
                }

                const int width = 12;
                const int height = 24;
                var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
                {
                    name = "MissingPersonArt",
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp,
                    hideFlags = HideFlags.HideAndDontSave,
                };
                var pixels = new Color32[width * height];
                Array.Fill(pixels, new Color32(255, 0, 255, 255));
                texture.SetPixels32(pixels);
                texture.Apply(false, true);
                _placeholder = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0f), PixelsPerUnit);
                _placeholder.name = "MissingPersonArt";
                _placeholder.hideFlags = HideFlags.HideAndDontSave;
                return _placeholder;
            }
        }
    }
}
