using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Pieces.Hazards
{
    /// <summary>
    /// <c>seek-building</c> (the insect plague roaming): while the effect has no building to go to (its target entity; one
    /// gone, or anything else, is dropped), every <c>every</c> turns counted back from <c>life</c> (the original looks when the
    /// life left, &amp; 0x3f is 0: turns 8, 72, 136 of a 200-turn plague) it takes as its target the selected building
    /// (<c>targets</c>: the plague's is a spiral of 167 cells round the cast point, not the caster's own) first in the
    /// original's spiral walk (<see cref="MapSpiral"/>; never the centre cell itself) that is not among the last
    /// <c>remember</c> chosen and, with <c>skipLevelOnly</c>, not one that stays out of play (models 18, 19). The chosen
    /// building is remembered in the first free slot, else a random one (rand % 10). State: the remembered buildings (index +
    /// 1).
    /// </summary>
    internal sealed class SeekBuildingPiece : IActionPiece
    {
        private const int Slots = 10;

        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("seek-building", PieceFamily.Action, "Picks the next building the effect goes to.", Slots,
            PieceParam.Selector("targets"), PieceParam.Int("every", 64, 1, 100000), PieceParam.Int("life", 200, 0, int.MaxValue),
            PieceParam.Int("remember", Slots, 1, Slots), PieceParam.Bool("skipLevelOnly", true));

        /// <summary>Drops a target that is not a standing building, then looks for one when due.</summary>
        public StepOutcome Run(ref PieceContext c)
        {
            World world = c.Services.World;
            if (!world.Entities.Effects.IsAlive(c.Effect))
            {
                return StepOutcome.Continue;
            }

            EntityId target = c.TargetEntity;
            if (target.Kind == EntityKind.Building && world.Entities.Buildings.IsAlive(target))
            {
                return StepOutcome.Continue;
            }

            if (!target.IsNone)
            {
                world.Entities.Effects.Get(c.Effect).TargetEntity = EntityId.None; // gone: back to roaming
                c.TargetEntity = EntityId.None;
            }

            if (((c.Arg(2) - c.Age) % c.Arg(1)) != 0)
            {
                return StepOutcome.Continue;
            }

            EntityId best = Choose(world, ref c);
            if (best.IsNone)
            {
                return StepOutcome.Continue;
            }

            world.Entities.Effects.Get(c.Effect).TargetEntity = best;
            Remember(ref c, best);
            return StepOutcome.Hit;
        }

        // The selected building first in the spiral walk round the selector's centre (the cast point).
        private static EntityId Choose(World world, ref PieceContext c)
        {
            MapMetrics metrics = world.Map.Metrics;
            CellCoord centre = metrics.CellOf(c.Target);
            int count = c.Services.Select(c.Arg(0), ref c);
            EntityId best = EntityId.None;
            int bestOrder = int.MaxValue;
            for (int i = 0; i < count; i++)
            {
                EntityId id = c.Services.Selection[i];
                if (id.Kind != EntityKind.Building || Remembered(ref c, id))
                {
                    continue;
                }

                ref BuildingData data = ref world.Entities.Buildings.Get(id);
                if (c.Arg(4) != 0 && world.Definitions.Building(data.Definition).Definition.Has(BuildingRoles.LevelOnly))
                {
                    continue;
                }

                CellCoord cell = metrics.CellOf(data.Transform.Position);
                int order = MapSpiral.Order(Wrap(cell.X - centre.X, metrics.CellsPerSide), Wrap(cell.Z - centre.Z, metrics.CellsPerSide));
                if (order >= 0 && order < bestOrder)
                {
                    best = id;
                    bestOrder = order;
                }
            }

            return best;
        }

        // The shortest way across the map edge.
        private static int Wrap(int d, int side)
        {
            d %= side;
            if (d > side / 2)
            {
                d -= side;
            }
            else if (d < -side / 2)
            {
                d += side;
            }

            return d;
        }

        private static bool Remembered(ref PieceContext c, EntityId building)
        {
            for (int i = 0; i < c.Arg(3); i++)
            {
                if (c.State[i] == building.Index + 1)
                {
                    return true;
                }
            }

            return false;
        }

        // The first empty slot, else a random one (in the original: rand % 10).
        private static void Remember(ref PieceContext c, EntityId building)
        {
            for (int i = 0; i < c.Arg(3); i++)
            {
                if (c.State[i] == 0)
                {
                    c.State[i] = building.Index + 1;
                    return;
                }
            }

            c.State[c.NextInt(c.Arg(3))] = building.Index + 1;
        }
    }
}
