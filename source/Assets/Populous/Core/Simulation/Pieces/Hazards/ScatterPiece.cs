using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Simulation.Behaviours.Activities;
using Populous.Simulation.Units;

namespace Populous.Simulation.Pieces.Hazards
{
    /// <summary>
    /// <c>scatter</c> (the plague's sting): the selected units go into the original's RUN_AWAY state
    /// (<see cref="FleeActivity"/>: random heading, 110, 64 turns, deselected; <c>fleeCue</c> where each starts) and take
    /// <c>damage</c> (not forced: the shield stops the damage, not the flight). Only the units that also pass the optional
    /// <c>fleeing</c> selector's filters (not its place) run; the others are only hurt: the plague's excludes the
    /// <c>carried</c>, so a whirlwind's person goes on round it (the original's state 26 would end the spiral).
    /// <c>damagePercent</c> adds that percent of each unit's maximum health (the reincarnation site's wave: half).
    /// <c>ejectRiders</c> first throws a selected rider out of its vehicle (the plague's sting); <c>unmask</c> takes a stung
    /// spy's disguise off.
    /// </summary>
    internal sealed class ScatterPiece : IActionPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("scatter", PieceFamily.Action, "The selected units run away and take damage.", 0,
            PieceParam.Selector("targets"), PieceParam.Int("damage", 0, 0, int.MaxValue), PieceParam.Cue("fleeCue", false),
            PieceParam.Selector("fleeing", false), PieceParam.Int("damagePercent", 0, 0, 100),
            PieceParam.Bool("ejectRiders"), PieceParam.Bool("unmask"));

        /// <inheritdoc />
        public StepOutcome Run(ref PieceContext c)
        {
            World world = c.Services.World;
            int count = c.Services.Select(c.Arg(0), ref c);
            List<EntityId> units = c.Services.Scratch;
            units.Clear();
            for (int i = 0; i < count; i++)
            {
                if (c.Services.Selection[i].Kind == EntityKind.Unit)
                {
                    units.Add(c.Services.Selection[i]);
                }
            }

            var source = new DamageSource(c.Owner, c.Effect, -1);
            int hit = units.Count;
            for (int i = 0; i < units.Count; i++)
            {
                EntityId unit = units[i];
                if (c.Arg(5) != 0 && world.Entities.Units.IsAlive(unit) && world.Entities.Units.Get(unit).InVehicle)
                {
                    world.Crew.ThrowOut(world, unit, world.Tick, world.Events);
                }

                if (Runs(ref c, unit))
                {
                    HazardPieces.Flee(world, unit, c.Arg(2), ref c);
                }

                // Unmasked before the damage, so a spy the sting kills does not change its look as a corpse.
                if (c.Arg(6) != 0)
                {
                    Combat.Disguise.Unmask(world, unit);
                }

                if (world.Entities.Units.IsAlive(unit))
                {
                    int damage = c.Arg(1) + (int)((long)world.Entities.Units.Get(unit).MaxHealth * c.Arg(4) / 100);
                    world.Harm.Damage(unit, damage, in source);
                }
            }

            units.Clear();
            return hit > 0 ? StepOutcome.Hit : StepOutcome.Continue;
        }

        // The fleeing filter: none = every unit hit runs.
        private static bool Runs(ref PieceContext c, EntityId unit)
        {
            if (c.Arg(3) < 0)
            {
                return true;
            }

            SelectorSpec spec = c.Services.Content.Tables.Selectors[c.Arg(3)];
            return c.Services.Selector.Fits(in spec, c.Tribe, unit);
        }
    }
}
