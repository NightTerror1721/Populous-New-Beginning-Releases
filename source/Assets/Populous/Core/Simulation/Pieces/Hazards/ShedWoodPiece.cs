using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Buildings;
using Populous.Simulation.Entities;
using Populous.Simulation.Resources;

namespace Populous.Simulation.Pieces.Hazards
{
    /// <summary>
    /// <c>shed-wood</c> (the whirlwind on a building): each selected building standing, not collapsing, with wood left (and,
    /// with <c>skipNeverSink</c>, not one that never sinks: vault, prison), with a chance of <c>chance</c> in <c>outOf</c>: the
    /// <c>before</c> actions run for it (target entity = the building; the whirlwind's <c>eject-occupants</c>); with
    /// <c>pile</c> a wood pile drops; it loses <c>units</c> units of wood (in the original: the stage follows, at most
    /// <c>stageCap</c>; none left, it vanishes at once); when its stage changed or it vanished, the <c>cue</c> plays and (with
    /// <c>faces</c>) the faces of the stage it lost go up the effect's spiral (<see cref="FlyingFaces"/>, the lift parameters),
    /// or, without <c>carried</c>, fly off on their own (the earthquake's effect 14). With <c>repairDelay</c> a building still
    /// standing gets its repair delay (effect 14 has none).
    /// </summary>
    internal sealed class ShedWoodPiece : IActionPiece
    {
        private const int Lift = 12;

        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("shed-wood", PieceFamily.Action, "The selected buildings shed wood by chance.", 0,
            LiftParams.With(PieceParam.Selector("targets"), PieceParam.Int("chance", 2, 0, 100000), PieceParam.Int("outOf", 8, 1, 100000),
            PieceParam.Actions("before", false), PieceParam.Bool("pile", true), PieceParam.Int("units", 1, 0, 1000), PieceParam.Int("stageCap", 3, 0, 255),
            PieceParam.Bool("skipNeverSink", true), PieceParam.Cue("cue", false), PieceParam.Bool("faces", true),
            PieceParam.Bool("carried", true), PieceParam.Bool("repairDelay", false)));

        /// <summary>Sheds wood off the selected buildings.</summary>
        public StepOutcome Run(ref PieceContext c)
        {
            World world = c.Services.World;
            List<EntityId> hit = c.Services.Scratch;
            hit.Clear();
            int count = c.Services.Select(c.Arg(0), ref c);
            for (int i = 0; i < count; i++)
            {
                if (c.Services.Selection[i].Kind == EntityKind.Building)
                {
                    hit.Add(c.Services.Selection[i]);
                }
            }

            bool any = false;
            for (int h = 0; h < hit.Count; h++)
            {
                EntityId building = hit[h];
                if (!world.Entities.Buildings.IsAlive(building) || world.Entities.Buildings.IsDestroyRequested(building))
                {
                    continue;
                }

                ref BuildingData data = ref world.Entities.Buildings.Get(building);
                if ((c.Arg(7) != 0 && !world.Definitions.Building(data.Definition).Definition.CanSink) || data.Phase == BuildingPhase.Collapsing || data.Wood <= 0)
                {
                    continue;
                }

                if (c.NextInt(c.Arg(2)) >= c.Arg(1))
                {
                    continue;
                }

                if (c.Arg(3) >= 0)
                {
                    PieceContext inner = c;
                    inner.TargetEntity = building;
                    c.Services.RunActions(c.Arg(3), ref inner);
                    c.Rng = inner.Rng;
                    if (!world.Entities.Buildings.IsAlive(building))
                    {
                        continue;
                    }
                }

                data = ref world.Entities.Buildings.Get(building);
                WorldCoord at = data.Transform.Position;
                int stage = data.Stage;
                if (c.Arg(4) != 0)
                {
                    Wood.DropPile(world, at);
                }

                BuildingDamage.HarmedBy(world, building, c.Owner);
                BuildingWood.Take(world, building, c.Arg(5), c.Arg(6), Events.SimEventKinds.BuildingDamaged, world.Tick, world.Events, out _);
                data = ref world.Entities.Buildings.Get(building);
                bool fell = data.Wood <= 0;
                if (!fell && c.Arg(11) != 0)
                {
                    BuildingDamage.SetRepairDelay(world, ref data); // the whirlwind: its plan waits to be repaired
                }

                if (!fell)
                {
                    BuildingDamage.StopWorking(world, building, world.Tick, world.Events); // damagedStopsWorking: under construction again
                    data = ref world.Entities.Buildings.Get(building);
                }

                if (fell || data.Stage != stage)
                {
                    if (c.Arg(9) != 0 && c.Arg(10) != 0)
                    {
                        world.Faces.Explode(building, stage, c.Effect, LiftParams.Read(ref c, Lift));
                    }
                    else if (c.Arg(9) != 0)
                    {
                        world.Faces.Explode(building, stage); // the earthquake's effect 14: no carrier, no throw (param 5 / 6 = 0)
                    }

                    c.Services.Cue(c.Effect, c.Arg(8), at);
                }

                if (fell)
                {
                    BuildingDamage.Vanish(world, building, world.Tick + (long)building.Raw, world.Tick, world.Events);
                }

                any = true;
            }

            hit.Clear();
            return any ? StepOutcome.Hit : StepOutcome.Continue;
        }
    }
}
