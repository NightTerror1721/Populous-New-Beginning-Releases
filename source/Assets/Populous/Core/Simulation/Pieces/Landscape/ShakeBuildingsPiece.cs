using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Simulation.Buildings;
using Populous.Simulation.Effects;

namespace Populous.Simulation.Pieces.Landscape
{
    /// <summary>
    /// <c>shake-buildings</c> (Earthquake): each selected building, in selection order, but those of definition <c>skip</c>
    /// (the vault, model 0x12), with a chance of <c>chance</c> in <c>outOf</c> (20 in 128): every occupant is put out, it takes
    /// <c>damage</c>, <c>effect</c> spawns on it and the <c>actions</c> run for it at once (target and target entity = the
    /// building; the earthquake's effect 14, which sheds wood).
    /// </summary>
    internal sealed class ShakeBuildingsPiece : IActionPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("shake-buildings", PieceFamily.Action, "Shakes the selected buildings.", 0,
            PieceParam.Selector("targets"), PieceParam.Int("chance", 20, 0, 100000), PieceParam.Int("outOf", 128, 1, 100000),
            PieceParam.Int("damage", 0, 0, int.MaxValue), PieceParam.Effect("effect", false), PieceParam.Definition("skip", "buildings", false),
            PieceParam.Actions("actions", false));

        /// <inheritdoc />
        public StepOutcome Run(ref PieceContext c)
        {
            World world = c.Services.World;
            List<EntityId> buildings = c.Services.Scratch;
            buildings.Clear();
            int count = c.Services.Select(c.Arg(0), ref c);
            for (int i = 0; i < count; i++)
            {
                EntityId id = c.Services.Selection[i];
                if (id.Kind == EntityKind.Building && (c.Arg(5) < 0 || world.Entities.Buildings.Get(id).Definition.Value != c.Arg(5)))
                {
                    buildings.Add(id);
                }
            }

            int shaken = 0;
            for (int b = 0; b < buildings.Count; b++)
            {
                EntityId building = buildings[b];
                if (!world.Entities.Buildings.IsAlive(building) || c.NextInt(c.Arg(2)) >= c.Arg(1))
                {
                    continue;
                }

                BuildingDamage.HarmedBy(world, building, c.Owner);
                HutOccupancy.EjectAll(world, building, world.Tick, world.Events);
                if (c.Arg(3) > 0)
                {
                    BuildingDamage.Apply(world, building, c.Arg(3));
                }

                if (!world.Entities.Buildings.IsAlive(building))
                {
                    shaken++;
                    continue;
                }

                var at = world.Entities.Buildings.Get(building).Transform.Position;
                if (c.Arg(4) >= 0)
                {
                    c.Services.Spawner.Spawn(c.Arg(4), new EffectSpawn { Owner = c.Owner, Target = at, TargetEntity = building });
                }

                if (c.Arg(6) >= 0)
                {
                    PieceContext inner = c;
                    inner.Target = at;
                    inner.TargetEntity = building;
                    c.Services.RunActions(c.Arg(6), ref inner);
                    c.Rng = inner.Rng;
                }

                shaken++;
            }

            buildings.Clear();
            return shaken > 0 ? StepOutcome.Hit : StepOutcome.Continue;
        }
    }
}
