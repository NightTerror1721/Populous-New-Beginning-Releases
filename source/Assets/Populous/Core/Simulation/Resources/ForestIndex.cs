using System;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Resources
{
    /// <summary>
    /// Wood units per 8 × 8-cell block (plan F8, D26): lets the consumers' wood searches skip blocks with no wood. A hint,
    /// rebuilt from the scenery pool by <c>scenery.wood</c> every growth step (a search re-checks the cells it uses), so it
    /// needs no hooks in every wood change. Not hashed (derived).
    /// </summary>
    public sealed class ForestIndex
    {
        /// <summary>Cells per block side.</summary>
        public const int BlockCells = 8;

        private readonly int[] _units;
        private readonly int _blocksPerSide;

        /// <summary>An index over a map of <paramref name="metrics"/>.</summary>
        public ForestIndex(MapMetrics metrics)
        {
            _blocksPerSide = Math.Max(1, metrics.CellsPerSide / BlockCells);
            _units = new int[_blocksPerSide * _blocksPerSide];
        }

        /// <summary>Wood units in the block of <paramref name="cell"/>.</summary>
        public int UnitsAt(CellCoord cell) => _units[BlockIndex(cell)];

        /// <summary>Counts the wood of every tree and pile again.</summary>
        public void Rebuild(EntityRegistry entities)
        {
            Array.Clear(_units, 0, _units.Length);
            EntityPool<SceneryData> scenery = entities.Scenery;
            for (int slot = 0; slot < scenery.HighWater; slot++)
            {
                if (!scenery.IsAliveSlot(slot))
                {
                    continue;
                }

                ref SceneryData item = ref scenery.AtSlot(slot);
                if (item.Wood <= 0 || (entities.Definitions.Scenery(item.Definition).Roles & (SceneryRoles.Tree | SceneryRoles.Pile)) == 0)
                {
                    continue;
                }

                _units[BlockIndex(entities.Metrics.CellOf(item.Transform.Position))] += item.Wood;
            }
        }

        private int BlockIndex(CellCoord cell) =>
            ((cell.X / BlockCells) % _blocksPerSide) + (((cell.Z / BlockCells) % _blocksPerSide) * _blocksPerSide);

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.AddArray(_units);
            // not saved, fixed at build: _blocksPerSide
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            reader.ReadArray(_units.AsSpan());
        }
    }
}
