using System;

namespace Populous.Conversion.Pack
{
    /// <summary>How the game uses a stored picture: what Unity's import settings say about the project's own files.</summary>
    public readonly struct ImageUse : IEquatable<ImageUse>
    {
        /// <summary>Hard pixels that do not repeat, one to a unit: most of the original's art.</summary>
        public static readonly ImageUse Pixels = new ImageUse(PackImageFilter.Point);

        /// <summary>Smoothed, not repeating.</summary>
        public static readonly ImageUse Smooth = new ImageUse(PackImageFilter.Bilinear);

        /// <summary>A use.</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="pixelsPerUnit"/> is not positive.</exception>
        public ImageUse(PackImageFilter filter, PackImageWrap wrapU = PackImageWrap.Clamp, PackImageWrap wrapV = PackImageWrap.Clamp, int pixelsPerUnit = 1)
        {
            if (pixelsPerUnit <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(pixelsPerUnit));
            }

            Filter = filter;
            WrapU = wrapU;
            WrapV = wrapV;
            PixelsPerUnit = pixelsPerUnit;
        }

        /// <summary>Sampling.</summary>
        public PackImageFilter Filter { get; }

        /// <summary>Outside the left and right borders.</summary>
        public PackImageWrap WrapU { get; }

        /// <summary>Outside the top and bottom borders.</summary>
        public PackImageWrap WrapV { get; }

        /// <summary>Pixels of a unit when drawn as a sprite.</summary>
        public int PixelsPerUnit { get; }

        /// <inheritdoc/>
        public bool Equals(ImageUse other) =>
            Filter == other.Filter && WrapU == other.WrapU && WrapV == other.WrapV && PixelsPerUnit == other.PixelsPerUnit;

        /// <inheritdoc/>
        public override bool Equals(object obj) => obj is ImageUse other && Equals(other);

        /// <inheritdoc/>
        public override int GetHashCode() => ((((int)Filter * 2) + (int)WrapU) * 2) + (int)WrapV + (PixelsPerUnit * 8);
    }
}
