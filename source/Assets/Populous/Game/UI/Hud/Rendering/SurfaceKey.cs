using System;

namespace Populous.UI.Hud.Rendering
{
    /// <summary>What a baked surface depends on: the recipe's name and size and the pieces' version and scale.</summary>
    public readonly struct SurfaceKey : IEquatable<SurfaceKey>
    {
        /// <summary>Builds a key.</summary>
        public SurfaceKey(string id, int width, int height, int piecesVersion, int scale)
        {
            Id = id;
            Width = width;
            Height = height;
            PiecesVersion = piecesVersion;
            Scale = scale;
        }

        /// <summary>The recipe's name.</summary>
        public string Id { get; }

        /// <summary>Width in virtual pixels.</summary>
        public int Width { get; }

        /// <summary>Height in virtual pixels.</summary>
        public int Height { get; }

        /// <summary>The piece source's version when baked.</summary>
        public int PiecesVersion { get; }

        /// <summary>Texels per virtual pixel.</summary>
        public int Scale { get; }

        /// <inheritdoc/>
        public bool Equals(SurfaceKey other) => Width == other.Width && Height == other.Height && PiecesVersion == other.PiecesVersion
            && Scale == other.Scale && string.Equals(Id, other.Id, StringComparison.Ordinal);

        /// <inheritdoc/>
        public override bool Equals(object obj) => obj is SurfaceKey other && Equals(other);

        /// <inheritdoc/>
        public override int GetHashCode()
        {
            unchecked
            {
                int h = Id != null ? StringComparer.Ordinal.GetHashCode(Id) : 0;
                h = (h * 397) ^ Width;
                h = (h * 397) ^ Height;
                h = (h * 397) ^ PiecesVersion;
                return (h * 397) ^ Scale;
            }
        }
    }
}
