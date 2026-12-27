using System;
using Populous.Core.Spatial;
using UnityEngine;

namespace Populous.Presentation.Terrain
{
    /// <summary>
    /// The points' dynamic light on the GPU: one texel per grid point holding the 0 … 31 the effects' terrain lights add to a
    /// land vertex's light <c>L</c> (32 + it), read exactly by the terrain shader (<c>_DynamicLight</c>). Copied only when the
    /// values change.
    /// </summary>
    public sealed class DynamicLightTexture : IDisposable
    {
        private readonly byte[] _texels;

        /// <summary>A texture for a map of <paramref name="metrics"/>.</summary>
        public DynamicLightTexture(MapMetrics metrics)
        {
            int side = metrics.CellsPerSide;
            _texels = new byte[side * side];
            Texture = new Texture2D(side, side, TextureFormat.R8, false, true)
            {
                name = "Dynamic light",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Repeat,
            };
            Texture.SetPixelData(_texels, 0);
            Texture.Apply(false, false);
        }

        /// <summary>The texture.</summary>
        public Texture2D Texture { get; private set; }

        /// <summary>Copies <paramref name="boosts"/> (row-major points; null = none) when they differ from the last copy.</summary>
        public void Refresh(byte[] boosts)
        {
            if (Texture == null)
            {
                return;
            }

            bool usable = boosts != null && boosts.Length == _texels.Length;
            if (usable ? boosts.AsSpan().SequenceEqual(_texels) : !HasAny(_texels))
            {
                return;
            }

            if (usable)
            {
                boosts.CopyTo(_texels, 0);
            }
            else
            {
                Array.Clear(_texels, 0, _texels.Length);
            }

            Texture.SetPixelData(_texels, 0);
            Texture.Apply(false, false);
        }

        private static bool HasAny(byte[] values)
        {
            foreach (byte v in values)
            {
                if (v != 0)
                {
                    return true;
                }
            }

            return false;
        }

        /// <inheritdoc />
        public void Dispose()
        {
            if (Texture == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(Texture);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(Texture);
            }

            Texture = null;
        }
    }
}
