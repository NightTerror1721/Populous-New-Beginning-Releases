using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Navigation;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Units
{
    /// <summary>
    /// A wild person's soul born again (the soul of model 1): while all the people are fewer than the wild people at the
    /// level's start plus <see cref="PerTribe"/> a tribe in play, a wild person of the same type comes out at a random point a
    /// person can stand on (in the original: from a random cell, 128 cells along one of four directions, then the next
    /// direction), facing heading 0. Not in network games in the original; ours always.
    /// </summary>
    internal static class WildRebirth
    {
        /// <summary>People a tribe in play adds to the room.</summary>
        public const int PerTribe = 6;

        /// <summary>Cells walked along each direction (in the original: 0x80 steps).</summary>
        public const int StepsPerDirection = 128;

        private static readonly int[] StepX = { 0, 1, 1, 1 };
        private static readonly int[] StepZ = { 1, 1, 0, -1 };

        /// <summary>Wild people alive and not dying in <paramref name="world"/>.</summary>
        internal static int CountWild(World world)
        {
            EntityPool<UnitData> units = world.Entities.Units;
            int count = 0;
            for (int slot = 0; slot < units.HighWater; slot++)
            {
                if (units.IsAliveSlot(slot) && units.ReadAtSlot(slot).Life != Populous.Simulation.Units.UnitLife.Dying
                    && world.Definitions.Unit(units.ReadAtSlot(slot).Definition).Role == UnitRole.Wild)
                {
                    count++;
                }
            }

            return count;
        }

        /// <summary>A wild person for the soul <paramref name="soul"/>, when there is room and a place; false otherwise.</summary>
        internal static bool TryReborn(World world, in UnitData soul)
        {
            if (world.Definitions.Unit(soul.Definition).Role != UnitRole.Wild || !HasRoom(world) || !TryFindPlace(world, out WorldCoord at))
            {
                return false;
            }

            int altitude = new TerrainSampler(world.Map).HeightAt(at);
            if (!world.Entities.TryCreateUnit(soul.Definition, soul.Owner, at, Angle.Zero, altitude, world.Tick, out _))
            {
                return false;
            }

            world.Tribes.Recount(world.Entities);
            return true;
        }

        // wild people + the tribes' people < wild at the start + 6 a tribe in play.
        private static bool HasRoom(World world)
        {
            int people = 0;
            int inPlay = 0;
            for (int raw = 0; raw <= TribeId.MaxTribes; raw++)
            {
                ref Tribes.TribeEconomyState state = ref world.Tribes[TribeId.FromRaw(raw)];
                people += state.People;
                inPlay += raw > 0 && state.InPlay ? 1 : 0;
            }

            return people < world.WildAtStart + (PerTribe * inPlay);
        }

        // a random cell, then up to 128 cells along a random one of four directions, then the next, until a person can stand.
        private static bool TryFindPlace(World world, out WorldCoord at)
        {
            MapMetrics map = world.Map.Metrics;
            NavLayer land = world.Navigation[0];
            NavMetrics nav = land.Grid.Metrics;
            int x = world.Rng.NextInt(map.CellsPerSide);
            int z = world.Rng.NextInt(map.CellsPerSide);
            int direction = world.Rng.NextInt(4);
            for (int tries = 0; tries < 4; tries++, direction = (direction + 1) & 3)
            {
                int cx = x;
                int cz = z;
                for (int step = 0; step < StepsPerDirection; step++)
                {
                    CellCoord cell = map.WrapCell(cx, cz);
                    at = map.CellCenter(cell);
                    if (ShoreLand.IsLandAt(world.Map, at) && land.Grid.IsUsable(nav.Wrap((cell.X * 2) + 1, (cell.Z * 2) + 1)))
                    {
                        return true;
                    }

                    cx += StepX[direction];
                    cz += StepZ[direction];
                }
            }

            at = default;
            return false;
        }
    }
}
