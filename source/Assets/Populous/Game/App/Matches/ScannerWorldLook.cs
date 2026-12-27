using System;
using Populous.Presentation.Terrain;
using Populous.Presentation.Worlds;
using Populous.UI.Scanner;
using UnityEngine;

namespace Populous.App.Matches
{
    /// <summary>
    /// The scanner's ground colours of a world (plan F13.5): its height-colour table, its palette (read back once from the GPU:
    /// the palette texture is not readable) and the terrain's live shading (the original's cell light).
    /// </summary>
    public sealed class ScannerWorldLook : IScannerLook
    {
        private readonly byte[] _heightColours;
        private readonly Color32[] _palette;
        private readonly TerrainView _terrain;

        private ScannerWorldLook(byte[] heightColours, Color32[] palette, TerrainView terrain)
        {
            _heightColours = heightColours;
            _palette = palette;
            _terrain = terrain;
        }

        /// <inheritdoc/>
        public ReadOnlySpan<byte> HeightColours => _heightColours;

        /// <inheritdoc/>
        public ReadOnlySpan<Color32> Palette => _palette;

        /// <summary>The look of <paramref name="terrain"/>'s world, or null when it has none (the scanner uses its plain ramp).</summary>
        public static ScannerWorldLook Of(TerrainView terrain)
        {
            WorldAsset world = terrain != null ? terrain.World : null;
            if (world == null || world.HeightColours == null || world.Palette == null)
            {
                return null;
            }

            byte[] heightColours = world.HeightColours.bytes; // a fresh copy each read: read once
            return heightColours.Length < WorldAsset.HeightColourBytes
                ? null
                : new ScannerWorldLook(heightColours, ReadPalette(world.Palette), terrain);
        }

        /// <inheritdoc/>
        public int LightAt(int x, int z)
        {
            TerrainShading shading = _terrain != null ? (_terrain.Texture?.Shading ?? _terrain.GpuTables?.Shading) : null;
            return shading != null ? shading[x, z] : 128;
        }

        // The 256 × 1 palette texture back from the GPU, byte-exact (sRGB in, sRGB out).
        private static Color32[] ReadPalette(Texture2D palette)
        {
            if (palette.isReadable)
            {
                return palette.GetPixels32();
            }

            RenderTexture rt = RenderTexture.GetTemporary(palette.width, palette.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture before = RenderTexture.active;
            Graphics.Blit(palette, rt);
            RenderTexture.active = rt;
            var copy = new Texture2D(palette.width, palette.height, TextureFormat.RGBA32, false, false);
            copy.ReadPixels(new Rect(0, 0, palette.width, palette.height), 0, 0, false);
            copy.Apply(false, false);
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(rt);
            Color32[] colours = copy.GetPixels32();
            UnityEngine.Object.Destroy(copy);
            return colours;
        }
    }
}
