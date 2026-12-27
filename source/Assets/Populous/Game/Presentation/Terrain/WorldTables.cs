using System;
using Populous.Presentation.Worlds;

namespace Populous.Presentation.Terrain
{
    /// <summary>
    /// The byte tables of a world, copied once out of its <see cref="WorldAsset"/> for the texture generators: height colours
    /// (1,152 × 256), slope colours (64 × 128), the terrain noise (256 × 256, signed) and the wave map (256 × 256).
    /// </summary>
    public sealed class WorldTables
    {
        /// <summary>Light levels: columns of the height-colour table.</summary>
        public const int LightLevels = 256;

        /// <summary>Colour codes: columns of the slope-colour table.</summary>
        public const int ColourCodes = 128;

        /// <summary>Side of the noise maps.</summary>
        public const int NoiseSide = 256;

        private readonly byte[] _heightColours;
        private readonly byte[] _slopeColours;
        private readonly sbyte[] _noise;
        private readonly byte[] _waterNoise;

        /// <summary>Tables from their bytes (copied).</summary>
        /// <exception cref="ArgumentException">A table has the wrong size.</exception>
        public WorldTables(ReadOnlySpan<byte> heightColours, ReadOnlySpan<byte> slopeColours, ReadOnlySpan<byte> noise, ReadOnlySpan<byte> waterNoise)
        {
            Check(heightColours, WorldAsset.HeightColourBytes, nameof(heightColours));
            Check(slopeColours, WorldAsset.SlopeColourBytes, nameof(slopeColours));
            Check(noise, WorldAsset.NoiseBytes, nameof(noise));
            Check(waterNoise, WorldAsset.NoiseBytes, nameof(waterNoise));
            _heightColours = heightColours.ToArray();
            _slopeColours = slopeColours.ToArray();
            _waterNoise = waterNoise.ToArray();
            _noise = new sbyte[noise.Length];
            for (int i = 0; i < _noise.Length; i++)
            {
                _noise[i] = unchecked((sbyte)noise[i]);
            }
        }

        /// <summary>The tables of <paramref name="world"/>.</summary>
        /// <exception cref="ArgumentException">A table is missing or has the wrong size.</exception>
        public static WorldTables From(WorldAsset world)
        {
            if (world == null || world.HeightColours == null || world.SlopeColours == null || world.Noise == null || world.WaterNoise == null)
            {
                throw new ArgumentException("the world is missing tables", nameof(world));
            }

            return new WorldTables(world.HeightColours.bytes, world.SlopeColours.bytes, world.Noise.bytes, world.WaterNoise.bytes);
        }

        /// <summary>[row × 256 + light] → colour code.</summary>
        public ReadOnlySpan<byte> HeightColours => _heightColours;

        /// <summary>[slope row × 128 + code] → palette index.</summary>
        public ReadOnlySpan<byte> SlopeColours => _slopeColours;

        /// <summary>[z × 256 + x] → signed noise.</summary>
        public ReadOnlySpan<sbyte> Noise => _noise;

        /// <summary>[z × 256 + x] → wave sample.</summary>
        public ReadOnlySpan<byte> WaterNoise => _waterNoise;

        private static void Check(ReadOnlySpan<byte> table, int size, string name)
        {
            if (table.Length != size)
            {
                throw new ArgumentException("expected " + size + " bytes, got " + table.Length, name);
            }
        }
    }
}
