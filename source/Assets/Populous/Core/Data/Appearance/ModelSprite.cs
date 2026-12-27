using System;

namespace Populous.Data.Appearance
{
    /// <summary>
    /// A model drawn as an upright sprite instead of a mesh (the original's plants, wood pile and rocks): a rectangle of
    /// the world model atlas, in pixels from its top-left corner, and the pixel of that rectangle that stands on the
    /// ground (from the rectangle's top-left; the original puts the bottom centre there). Its colours are the world's,
    /// so the importer writes it into every world's atlas at the same place.
    /// </summary>
    public sealed class ModelSprite
    {
        /// <summary>A sprite.</summary>
        /// <exception cref="ArgumentException">A negative corner, an empty size or a pivot outside the rectangle.</exception>
        public ModelSprite(int x, int y, int width, int height, int pivotX, int pivotY)
        {
            if (x < 0 || y < 0 || width <= 0 || height <= 0)
            {
                throw new ArgumentException("a sprite rectangle needs a corner of 0 or more and a size above 0, got (" + x + ", " + y + ") " + width + " x " + height);
            }

            if (pivotX < 0 || pivotX > width || pivotY < 0 || pivotY > height)
            {
                throw new ArgumentException("the sprite's pivot (" + pivotX + ", " + pivotY + ") is outside its " + width + " x " + height + " rectangle");
            }

            X = x;
            Y = y;
            Width = width;
            Height = height;
            PivotX = pivotX;
            PivotY = pivotY;
        }

        /// <summary>Left of the rectangle in the atlas (pixels).</summary>
        public int X { get; }

        /// <summary>Top of the rectangle in the atlas (pixels from the top).</summary>
        public int Y { get; }

        /// <summary>Width in pixels.</summary>
        public int Width { get; }

        /// <summary>Height in pixels.</summary>
        public int Height { get; }

        /// <summary>Ground point from the rectangle's left (pixels).</summary>
        public int PivotX { get; }

        /// <summary>Ground point from the rectangle's top (pixels; <see cref="Height"/> = its bottom edge).</summary>
        public int PivotY { get; }
    }
}
