using System;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;

namespace Populous.Simulation.Definitions
{
    /// <summary>
    /// A footprint with its four quarter turns precomputed (plan F9.2, D1): per quarter, the cells that are part of it
    /// (offsets from the anchor, grid order) and its points as world offsets from the centre of the anchor cell. Built once
    /// per match; no allocation after that.
    /// </summary>
    public sealed class FootprintStats
    {
        private readonly FootprintCell[][] _cells = new FootprintCell[4][];
        private readonly WorldOffset[] _spawn = new WorldOffset[4];
        private readonly WorldOffset[] _entrance = new WorldOffset[4];
        private readonly WorldOffset[] _chimney = new WorldOffset[4];
        private readonly WorldOffset[][] _smoke = new WorldOffset[4][];
        private readonly int[][] _fireSizes = new int[4][];
        private readonly WorldOffset[][] _attach = new WorldOffset[4][];
        private int[] _attachHeights = System.Array.Empty<int>();
        private readonly int[] _levelPoints = new int[4];
        private readonly int[] _radius = new int[4];

        /// <summary>The stats of <paramref name="definition"/>.</summary>
        public FootprintStats(FootprintDefinition definition)
        {
            Source = definition ?? throw new ArgumentNullException(nameof(definition));
            for (int q = 0; q < 4; q++)
            {
                FootprintShape shape = FootprintRotation.ShapeAt(definition, q);
                int count = 0;
                for (int z = 0; z < shape.Depth; z++)
                {
                    for (int x = 0; x < shape.Width; x++)
                    {
                        count += shape[x, z] != FootprintCellFlags.None ? 1 : 0;
                    }
                }

                var cells = new FootprintCell[count];
                int n = 0;
                int radius = 0;
                for (int z = 0; z < shape.Depth; z++)
                {
                    for (int x = 0; x < shape.Width; x++)
                    {
                        FootprintCellFlags flags = shape[x, z];
                        if (flags == FootprintCellFlags.None)
                        {
                            continue;
                        }

                        var offset = new CellCoord(x - shape.Anchor.X, z - shape.Anchor.Z);
                        cells[n++] = new FootprintCell(offset, flags);
                        radius = Math.Max(radius, Math.Max(Math.Abs(offset.X), Math.Abs(offset.Z)));
                        _levelPoints[q] += (flags & FootprintCellFlags.Level) != 0 ? 1 : 0;
                    }
                }

                _cells[q] = cells;
                _radius[q] = radius + 1;
                _spawn[q] = Offset(shape.Spawn);
                _entrance[q] = Offset(shape.Entrance);
                _chimney[q] = Offset(shape.Chimney);
                var smoke = new WorldOffset[shape.SmokePoints.Count];
                var sizes = new int[smoke.Length];
                for (int i = 0; i < smoke.Length; i++)
                {
                    smoke[i] = Offset(shape.SmokePoints[i]);
                    sizes[i] = shape.SmokePoints[i].Size;
                }

                _smoke[q] = smoke;
                _fireSizes[q] = sizes;
                var attach = new WorldOffset[shape.AttachPoints.Count];
                for (int i = 0; i < attach.Length; i++)
                {
                    attach[i] = Offset(shape.AttachPoints[i]);
                }

                _attach[q] = attach;
                if (q == 0)
                {
                    _attachHeights = new int[shape.AttachHeights.Count];
                    for (int i = 0; i < _attachHeights.Length; i++)
                    {
                        _attachHeights[i] = shape.AttachHeights[i];
                    }
                }
            }
        }

        /// <summary>The definition.</summary>
        public FootprintDefinition Source { get; }

        /// <summary>The footprint's id.</summary>
        public string Id => Source.Id;

        /// <summary>The quarter turn (0 … 3) of a building heading (the original: heading / 512).</summary>
        public static int QuarterOf(Angle heading) => (heading.Steps & Angle.StepMask) >> 9;

        /// <summary>The cells at <paramref name="quarter"/> quarter turns.</summary>
        public ReadOnlySpan<FootprintCell> Cells(int quarter) => _cells[quarter & 3];

        /// <summary>Level points at <paramref name="quarter"/>.</summary>
        public int LevelPointCount(int quarter) => _levelPoints[quarter & 3];

        /// <summary>Largest distance in cells (each axis) from the anchor to the footprint's edge, plus one.</summary>
        public int RadiusCells(int quarter) => _radius[quarter & 3];

        /// <summary>Where a new brave appears.</summary>
        public WorldOffset Spawn(int quarter) => _spawn[quarter & 3];

        /// <summary>The door point.</summary>
        public WorldOffset Entrance(int quarter) => _entrance[quarter & 3];

        /// <summary>Where chimney smoke rises.</summary>
        public WorldOffset Chimney(int quarter) => _chimney[quarter & 3];

        /// <summary>Attach points turned <paramref name="quarter"/> (effects, the drum tower's guard on point 1).</summary>
        public ReadOnlySpan<WorldOffset> AttachPoints(int quarter) => _attach[quarter & 3];

        /// <summary>Height above the ground of attach point <paramref name="index"/>, world units (0 when none).</summary>
        public int AttachHeight(int index) => index >= 0 && index < _attachHeights.Length ? _attachHeights[index] : 0;

        /// <summary>Smoke points.</summary>
        public ReadOnlySpan<WorldOffset> SmokePoints(int quarter) => _smoke[quarter & 3];

        /// <summary>
        /// Fire size of each smoke point (same order as <see cref="SmokePoints"/>), in 1/16 of the fire object: the shape's
        /// middle byte + 1; 0 when the footprint gives none.
        /// </summary>
        public ReadOnlySpan<int> FireSizes(int quarter) => _fireSizes[quarter & 3];

        private static WorldOffset Offset(FootprintPoint point) => WorldOffset.FromUnits(point.X, point.Z);
    }
}
