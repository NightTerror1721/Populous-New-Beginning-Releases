using System;
using Populous.Core.Spatial;

namespace Populous.AI.Bench
{
    /// <summary>What <see cref="SkirmishMap"/> generates: size, shape, tribes and seed.</summary>
    public sealed class SkirmishMapSpec
    {
        /// <summary>Most tribes on a map.</summary>
        public const int MaxTribes = 8;

        /// <summary>A spec of <paramref name="tribes"/> (2-8) tribes on a <paramref name="size"/> map of <paramref name="shape"/>.</summary>
        /// <exception cref="ArgumentOutOfRangeException">
        /// Fewer than 2 or more than 8 tribes, a map under 64 cells, or Islands for more than 4 tribes under 128 cells (they would merge).
        /// </exception>
        public SkirmishMapSpec(MapSize size, SkirmishShape shape, int tribes, ulong seed)
        {
            if (tribes < 2 || tribes > MaxTribes)
            {
                throw new ArgumentOutOfRangeException(nameof(tribes), "A skirmish has 2 to 8 tribes.");
            }

            if ((int)size < (int)MapSize.Small)
            {
                throw new ArgumentOutOfRangeException(nameof(size));
            }

            if (shape == SkirmishShape.Islands && tribes > 4 && (int)size < (int)MapSize.Medium)
            {
                throw new ArgumentOutOfRangeException(nameof(tribes), "Islands for more than 4 tribes need a map of 128 cells or more.");
            }

            Size = size;
            Shape = shape;
            Tribes = tribes;
            Seed = seed;
        }

        /// <summary>Map side in cells.</summary>
        public MapSize Size { get; }

        /// <summary>The kind of land.</summary>
        public SkirmishShape Shape { get; }

        /// <summary>Tribes (1 … <see cref="Tribes"/>), all computer-controlled, no alliances.</summary>
        public int Tribes { get; }

        /// <summary>The seed of the relief, the coasts and the trees.</summary>
        public ulong Seed { get; }
    }
}
