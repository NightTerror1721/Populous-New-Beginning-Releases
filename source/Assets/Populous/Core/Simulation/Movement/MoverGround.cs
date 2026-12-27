using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Movement
{
    /// <summary>
    /// The terrain-change hook of movers (in the original: every thing on the rebuilt cells gets TF 4): every refreshed region
    /// (grown by one cell: corner points) marks the people and vehicles on it <see cref="BodyFlags.Settle"/>, then passes the
    /// region on. The locomotion settles them (<see cref="Settle"/>). Not marked: people inside a building (the drum tower's
    /// guard stands on the tower), people held by an angel, the carried or knocked off their feet (their own motion grounds
    /// them), and the drowning (TF 2, <see cref="IGroundingPolicy"/>: they sink on their own). No allocation.
    /// </summary>
    public sealed class MoverGround : ITerrainChangeSink
    {
        private readonly World _world;
        private readonly ITerrainChangeSink _next;

        /// <summary>The hook for <paramref name="world"/>, forwarding to <paramref name="next"/> (may be null).</summary>
        public MoverGround(World world, ITerrainChangeSink next)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
            _next = next;
        }

        /// <inheritdoc />
        public void OnTerrainRefreshed(CellRegion cells, CellBlockSet changedBlocks)
        {
            Mark(cells);
            _next?.OnTerrainRefreshed(cells, changedBlocks);
        }

        /// <summary>Marks the movers standing on <paramref name="region"/> grown by one cell.</summary>
        public void Mark(in CellRegion region)
        {
            MapMetrics metrics = _world.Map.Metrics;
            CellRegion cells = region.Expand(1, metrics);
            EntityRegistry entities = _world.Entities;
            for (int i = 0; i < cells.Count; i++)
            {
                int cell = metrics.CellIndex(cells.CellAt(i, metrics));
                for (int slot = entities.UnitIndex.First(cell); slot != Spatial.SpatialIndex.None; slot = entities.UnitIndex.Next(slot))
                {
                    ref readonly UnitData unit = ref entities.Units.AtSlot(slot);
                    if (unit.Inside.IsNone && !_world.Grounding.SinksOnItsOwn(in unit))
                    {
                        MarkMover(entities.Units.IdAt(slot));
                    }
                }

                for (int slot = entities.VehicleIndex.First(cell); slot != Spatial.SpatialIndex.None; slot = entities.VehicleIndex.Next(slot))
                {
                    MarkMover(entities.Vehicles.IdAt(slot));
                }
            }
        }

        /// <summary>
        /// One tick of a marked standing mover (the mark cleared): on the ground it rises onto it when the ground rose over it;
        /// a walker the ground fell away from falls (the in-air branch: gravity, <see cref="PushPhysics"/> lands it; one that
        /// cannot be pushed is put down). A boat ashore does the same over the land.
        /// </summary>
        internal static void Settle(in TerrainSampler ground, IMoverPool pool, int slot, ref MoverState m, long tick)
        {
            MovementProfile profile = pool.Stats(slot).Profile;
            HeightMode mode = profile.Height;
            ref EntityTransform transform = ref pool.Transform(slot);
            int floor = ground.HeightAt(transform.Position);
            bool sea = mode == HeightMode.SeaSurface;
            if (sea && transform.Altitude < 0)
            {
                return; // sinking: vehicles.life moves it
            }

            if (sea)
            {
                floor = Math.Max(0, floor); // a boat ashore sits on the land, one afloat on the sea
            }

            bool falls = (mode == HeightMode.Ground || sea) && profile.Push != null;
            if (transform.Altitude < floor || (transform.Altitude > floor && mode == HeightMode.Ground && !falls))
            {
                pool.Move(slot, transform.Position, floor, m.BodyHeading, tick);
            }
            else if (transform.Altitude > floor && falls && m.PushY == 0)
            {
                m.PushY = -1; // in the air: the push's gravity brings it down from its next turn (as MoverPush.Hop)
            }
        }

        private void MarkMover(EntityId id)
        {
            if (_world.Movers.TryGet(id, out IMoverPool pool, out int slot))
            {
                ref MoverState m = ref pool.Mover(slot);
                BodyMachine.MarkSettle(ref m); // only on its feet: a push, a whirlwind or a hunter's hand holds the others
            }
        }
    }
}
