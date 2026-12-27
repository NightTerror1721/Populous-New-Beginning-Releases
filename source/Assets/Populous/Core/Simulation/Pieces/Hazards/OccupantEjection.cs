using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Simulation.Buildings;
using Populous.Simulation.Units;

namespace Populous.Simulation.Pieces.Hazards
{
    /// <summary>Puts the people out of a building, as the hazards do.</summary>
    internal static class OccupantEjection
    {
        /// <summary>Every occupant out at the door (the whirlwind).</summary>
        internal static void All(World world, EntityId building) => HutOccupancy.EjectAll(world, building, world.Tick, world.Events);

        /// <summary>
        /// Up to <paramref name="max"/> occupants out (0 = all), with <paramref name="flee"/> each sent running (state 26,
        /// <paramref name="fleeCue"/> where it starts, <see cref="HazardPieces.Flee"/>), and hurt by <paramref name="damage"/>
        /// (the plague, flee, 100); <paramref name="unmask"/> takes a spy's disguise off. <paramref name="scratch"/> holds the
        /// occupants while they leave (empty again after).
        /// </summary>
        internal static int Some(World world, EntityId building, int max, bool flee, int damage, int fleeCue, bool unmask,
            List<EntityId> scratch,
            ref PieceContext c)
        {
            ReadOnlySpan<EntityId> occupants = world.Rosters.Of(building.Index, RosterKind.Occupants);
            scratch.Clear();
            foreach (EntityId unit in occupants)
            {
                scratch.Add(unit);
            }

            var source = new DamageSource(c.Owner, c.Effect, -1);
            int ejected = 0;
            foreach (EntityId unit in scratch)
            {
                if (max > 0 && ejected >= max)
                {
                    break;
                }

                if (!world.Entities.Units.IsAlive(unit) || world.Entities.Units.Get(unit).Inside != building)
                {
                    continue;
                }

                HutOccupancy.Leave(world, unit, world.Tick, world.Events);
                if (flee)
                {
                    HazardPieces.Flee(world, unit, fleeCue, ref c);
                }

                if (unmask)
                {
                    Combat.Disguise.Unmask(world, unit);
                }

                if (world.Entities.Units.IsAlive(unit) && damage > 0)
                {
                    world.Harm.Damage(unit, damage, in source);
                }

                ejected++;
            }

            scratch.Clear();
            return ejected;
        }
    }
}
