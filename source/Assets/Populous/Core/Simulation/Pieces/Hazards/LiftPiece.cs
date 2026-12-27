using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Data.Definitions;
using Populous.Simulation.Buildings;
using Populous.Simulation.Hazards;

namespace Populous.Simulation.Pieces.Hazards
{
    /// <summary>
    /// <c>lift</c> (the whirlwind's people): the selected people, and the occupants of the selected buildings (put out first)
    /// that pass the <c>targets</c> filters, are caught: deselected, they stop, and go round the effect on its spiral
    /// (<see cref="WhirlwindCarries"/>, the lift parameters <see cref="LiftParams"/>) from point rand(<c>startRoll</c>) + 1
    /// (rand &amp; 7) to the spiral's last while it does not collapse (<c>active</c> turns); then thrown at a random heading
    /// (192, 230 up); landing on land at <c>landMinSpeed</c> (100) or faster they play their landing cue and effect, at
    /// <c>fallSpeed</c> (200) or faster they take <c>fallDamage</c>, forced through the shield (<see cref="Falls"/>). Any
    /// tribe's, the caster's shaman too; people already carried are left alone. Sounds: <c>grabCue</c> (0xd2) /
    /// <c>shamanGrabCue</c> (0x1a), in flight <c>flightCue</c> (0xc4 while going up at <c>flightMinUp</c>) /
    /// <c>shamanFlightCue</c>, landing <c>landCue</c> (9, none for the wild with <c>silentWild</c>) / <c>shamanLandCue</c>
    /// (0x1b) and the <c>landEffect</c> (smoke). Each carry draws from its own stream, derived from the effect's.
    /// </summary>
    internal sealed class LiftPiece : IActionPiece
    {
        private const int Lift = 17;

        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("lift", PieceFamily.Action, "Catches the selected people in the effect's spiral, then throws them.", 0,
            LiftParams.With(PieceParam.Selector("targets"), PieceParam.Selector("buildings", false), PieceParam.Int("active", 200, 0, int.MaxValue),
            PieceParam.Int("fallDamage", 700, 0, int.MaxValue), PieceParam.Int("fallSpeed", 200, 0, 4096), PieceParam.Definition("death", "deaths", false),
            PieceParam.Cue("grabCue", false), PieceParam.Cue("shamanGrabCue", false), PieceParam.Cue("flightCue", false),
            PieceParam.Cue("shamanFlightCue", false), PieceParam.Int("flightMinUp", 91, int.MinValue, int.MaxValue), PieceParam.Cue("landCue", false),
            PieceParam.Cue("shamanLandCue", false), PieceParam.Effect("landEffect", false), PieceParam.Int("startRoll", 8, 1, 4096),
            PieceParam.Int("landMinSpeed", 100, 0, 4096), PieceParam.Bool("silentWild", true)));

        /// <summary>Catches the selected people (and the selected buildings' occupants).</summary>
        public StepOutcome Run(ref PieceContext c)
        {
            World world = c.Services.World;
            List<EntityId> caught = c.Services.Scratch;
            caught.Clear();
            int buildings = c.Services.Select(c.Arg(1), ref c);
            for (int i = 0; i < buildings; i++)
            {
                if (c.Services.Selection[i].Kind == EntityKind.Building)
                {
                    caught.Add(c.Services.Selection[i]);
                }
            }

            // People in the cell's buildings come out, then are caught with the rest.
            int firstPerson = caught.Count;
            for (int b = 0; b < firstPerson; b++)
            {
                EntityId building = caught[b];
                ReadOnlySpan<EntityId> occupants = world.Rosters.Of(building.Index, RosterKind.Occupants);
                for (int k = occupants.Length - 1; k >= 0; k--)
                {
                    occupants = world.Rosters.Of(building.Index, RosterKind.Occupants);
                    if (k >= occupants.Length)
                    {
                        continue;
                    }

                    EntityId unit = occupants[k];
                    if (world.Entities.Units.IsAlive(unit) && world.Entities.Units.Get(unit).Inside == building)
                    {
                        // Out they come; caught only when the targets' filters let them (in the original: never the shielded or
                        // an angel).
                        HutOccupancy.Leave(world, unit, world.Tick, world.Events);
                        if (c.Services.Fits(c.Arg(0), ref c, unit))
                        {
                            caught.Add(unit);
                        }
                    }
                }
            }

            int count = c.Services.Select(c.Arg(0), ref c);
            for (int i = 0; i < count; i++)
            {
                if (c.Services.Selection[i].Kind == EntityKind.Unit)
                {
                    caught.Add(c.Services.Selection[i]);
                }
            }

            var rule = new FallRule
            {
                MinFallSpeed = c.Arg(4),
                LandMinSpeed = c.Arg(15),
                SilentWild = c.Arg(16) != 0,
                FlightCue = c.Arg(8),
                ShamanFlightCue = c.Arg(9),
                FlightMinUp = c.Arg(10),
                LandCue = c.Arg(11),
                ShamanLandCue = c.Arg(12),
                LandEffect = c.Arg(13),
            };
            SpiralLift lift = LiftParams.Read(ref c, Lift);
            bool any = false;
            for (int i = firstPerson; i < caught.Count; i++)
            {
                EntityId unit = caught[i];
                if (!world.Harm.IsHarmable(unit) || !world.Entities.Units.Get(unit).Inside.IsNone || world.Carries.IsCarried(unit)
                    || Behaviours.ActivityMachine.IsLocked(in world.Entities.Units.Get(unit))) // in a hunter's hand (carried)
                {
                    continue;
                }

                world.Carries.AddPerson(unit, c.Effect, c.NextInt(c.Arg(14)), c.Arg(2), c.Arg(3), c.Arg(5), in rule, in lift, LiftParams.StreamFor(ref c, unit));
                bool shaman = world.Definitions.Unit(world.Entities.Units.Get(unit).Definition).Role == UnitRole.Shaman;
                c.Services.Cue(unit, shaman ? c.Arg(7) : c.Arg(6), world.Entities.Units.Get(unit).Transform.Position); // on the person
                any = true;
            }

            caught.Clear();
            return any ? StepOutcome.Hit : StepOutcome.Continue;
        }
    }
}
