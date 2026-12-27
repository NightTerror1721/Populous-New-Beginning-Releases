using System;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Behaviours.Activities;
using Populous.Simulation.Buildings;
using Populous.Simulation.Entities;
using Populous.Simulation.Statuses;

namespace Populous.Simulation.Hunters
{
    /// <summary>
    /// Whom a flying hunter goes for: a target on the whole map (sub-state 4), a victim round it and the people that run from
    /// its dive. No allocation.
    /// </summary>
    internal static class HunterSearch
    {
        // Victim ranks: anyone close first, then hunters, shamans, firewarriors, others, building occupants; a victim another
        // hunter already hunts only when nothing else is there (its first pass skips them).
        private const int RankClose = 0;
        private const int RankHunter = 1;
        private const int RankShaman = 2;
        private const int RankFirewarrior = 3;
        private const int RankOther = 4;
        private const int RankOccupant = 5;
        private const int RankHunted = 8;

        /// <summary>
        /// The whole-map target (sub-state 4): with an enemy hunter anywhere, the nearest one (which its search round it then
        /// refuses); else the nearest enemy person that may be hunted (<see cref="IsPrey"/>). A focused hunter goes for the
        /// other tribe's shaman. None when nobody.
        /// </summary>
        internal static EntityId WholeMap(World world, EntityId hunter, in HunterState s)
        {
            ref UnitData me = ref world.Entities.Units.Get(hunter);
            if ((s.Flags & HunterFlags.Focused) != 0)
            {
                return Shaman(world, me.Owner);
            }

            WorldCoord at = me.Transform.Position;
            TribeId owner = me.Owner;
            EntityId best = EntityId.None;
            long bestDistance = long.MaxValue;
            FlyingHunters hunters = world.Hunters;
            for (int slot = 0; slot < hunters.Slots; slot++)
            {
                EntityId other = hunters.AtSlot(slot).Unit;
                if (other.IsNone || other == hunter || !world.Harm.IsHarmable(other)
                    || !world.Relations.AreEnemies(owner, world.Entities.Units.Get(other).Owner))
                {
                    continue;
                }

                long d = world.Map.Metrics.DistanceSquaredRaw(at, world.Entities.Units.Get(other).Transform.Position);
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = other;
                }
            }

            if (!best.IsNone)
            {
                return best;
            }

            EntityPool<UnitData> units = world.Entities.Units;
            for (int slot = 0; slot < units.HighWater; slot++)
            {
                if (!units.IsAliveSlot(slot))
                {
                    continue;
                }

                EntityId id = units.IdAt(slot);
                if (!IsPrey(world, id, owner) || !units.AtSlot(slot).Inside.IsNone)
                {
                    continue;
                }

                long d = world.Map.Metrics.DistanceSquaredRaw(at, units.AtSlot(slot).Transform.Position);
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = id;
                }
            }

            return best;
        }

        /// <summary>
        /// The victim round the hunter (13 × 13 cells): people of enemy tribes that may be hunted and the first live occupant
        /// of their buildings; anyone within 0x481 first, then hunters, shamans, firewarriors, others, occupants, nearest
        /// first, those another hunter hunts last. A focused hunter takes the other tribe's shaman.
        /// </summary>
        internal static EntityId Round(World world, EntityId hunter, in HunterState s)
        {
            ref UnitData me = ref world.Entities.Units.Get(hunter);
            if ((s.Flags & HunterFlags.Focused) != 0)
            {
                return Shaman(world, me.Owner);
            }

            HunterRules r = world.Definitions.Source.Behaviour.Hunter;
            MapMetrics metrics = world.Map.Metrics;
            WorldCoord at = me.Transform.Position;
            TribeId owner = me.Owner;
            CellCoord centre = metrics.CellOf(at);
            EntityId best = EntityId.None;
            int bestRank = int.MaxValue;
            long bestDistance = long.MaxValue;
            long close = (long)r.CloseFirst << WorldCoord.SubUnitBits;
            close *= close;
            EntityRegistry e = world.Entities;
            for (int dz = -r.SearchCells; dz <= r.SearchCells; dz++)
            {
                for (int dx = -r.SearchCells; dx <= r.SearchCells; dx++)
                {
                    int cell = metrics.CellIndex(metrics.WrapCell(centre.X + dx, centre.Z + dz));
                    for (int slot = e.UnitIndex.First(cell); slot != Spatial.SpatialIndex.None; slot = e.UnitIndex.Next(slot))
                    {
                        EntityId id = e.Units.IdAt(slot);
                        if (id == hunter || !IsPrey(world, id, owner))
                        {
                            continue;
                        }

                        long d = metrics.DistanceSquaredRaw(at, e.Units.AtSlot(slot).Transform.Position);
                        int rank = d <= close ? RankClose : RankOf(world, e.Units.AtSlot(slot).Definition);
                        Consider(world, hunter, id, rank, d, ref best, ref bestRank, ref bestDistance);
                    }

                    for (int slot = e.BuildingIndex.First(cell); slot != Spatial.SpatialIndex.None; slot = e.BuildingIndex.Next(slot))
                    {
                        ref BuildingData building = ref e.Buildings.AtSlot(slot);
                        if (!world.Relations.AreEnemies(owner, building.Owner))
                        {
                            continue;
                        }

                        EntityId occupant = FirstOccupant(world, slot, e.Buildings.IdAt(slot));
                        if (!occupant.IsNone)
                        {
                            Consider(world, hunter, occupant, RankOccupant, metrics.DistanceSquaredRaw(at, building.Transform.Position), ref best, ref bestRank,
                                ref bestDistance);
                        }
                    }
                }
            }

            return best;
        }

        /// <summary>
        /// True when <paramref name="unit"/> may be hunted by a hunter of <paramref name="owner"/>: alive and harmable, of an
        /// enemy tribe (in the original: allies are spared), not invisible to it, not held or carried already, not thrown.
        /// </summary>
        internal static bool IsPrey(World world, EntityId unit, TribeId owner)
        {
            if (!world.Harm.IsHarmable(unit))
            {
                return false;
            }

            ref UnitData data = ref world.Entities.Units.Get(unit);
            return world.Relations.AreEnemies(owner, data.Owner) && data.Health > 0 && !data.Statuses.Has(StatusModifierKind.HiddenFromOthers)
                && !data.InVehicle
                && data.Activity.Kind != ActivityKinds.Held && !world.Carries.IsCarried(unit) && !world.Falls.IsFalling(unit);
        }

        /// <summary>True when <paramref name="unit"/> is a garrison's occupant (the drum tower).</summary>
        internal static bool InGarrison(World world, EntityId unit)
        {
            ref UnitData data = ref world.Entities.Units.Get(unit);
            return !data.Inside.IsNone && HutOccupancy.IsShown(world, data.Inside);
        }

        /// <summary>
        /// The dive's scare (two turns in): everyone of another tribe than the hunter's (allies, the wild and the invisible
        /// too, not shamans or hunters) in the cells round the victim runs off (state 26) away from the hunter, ± 0x1c7.
        /// </summary>
        internal static void Scare(World world, EntityId hunter, EntityId victim)
        {
            HunterRules r = world.Definitions.Source.Behaviour.Hunter;
            MapMetrics metrics = world.Map.Metrics;
            EntityRegistry e = world.Entities;
            TribeId owner = e.Units.Get(hunter).Owner;
            WorldCoord from = e.Units.Get(hunter).Transform.Position;
            WorldCoord to = e.Units.Get(victim).Transform.Position;
            Angle away = Angle.Atan2(metrics.Offset(from, to));
            CellCoord centre = metrics.CellOf(to);
            for (int dz = -r.ScareCells; dz <= r.ScareCells; dz++)
            {
                for (int dx = -r.ScareCells; dx <= r.ScareCells; dx++)
                {
                    int cell = metrics.CellIndex(metrics.WrapCell(centre.X + dx, centre.Z + dz));
                    int slot = e.UnitIndex.First(cell);
                    while (slot != Spatial.SpatialIndex.None)
                    {
                        int next = e.UnitIndex.Next(slot); // fleeing does not move it at once, but keep the walk safe
                        ref UnitData unit = ref e.Units.AtSlot(slot);
                        UnitRole role = world.Definitions.Unit(unit.Definition).Role;
                        // A unit a hunter holds or threw is left alone (its hunter carries it on; it would fly off fleeing).
                        if (unit.Owner != owner && role != UnitRole.Shaman && role != UnitRole.AngelOfDeath && !HeldActivity.IsHeld(in unit))
                        {
                            int spread = world.Rng.NextInt((r.ScareSpread * 2) + 1) - r.ScareSpread;
                            FleeActivity.BeginAway(world, e.Units.IdAt(slot), away + spread);
                        }

                        slot = next;
                    }
                }
            }
        }

        private static void Consider(World world, EntityId hunter, EntityId id, int rank, long distance, ref EntityId best, ref int bestRank,
            ref long bestDistance)
        {
            if (world.Hunters.IsHunted(id, hunter))
            {
                rank += RankHunted;
            }

            if (rank < bestRank || (rank == bestRank && distance < bestDistance))
            {
                best = id;
                bestRank = rank;
                bestDistance = distance;
            }
        }

        private static int RankOf(World world, DefinitionIndex definition)
        {
            switch (world.Definitions.Unit(definition).Role)
            {
                case UnitRole.AngelOfDeath:
                    return RankHunter;
                case UnitRole.Shaman:
                    return RankShaman;
                case UnitRole.Firewarrior:
                    return RankFirewarrior;
                default:
                    return RankOther;
            }
        }

        // The building's first live occupant (six slots).
        private static EntityId FirstOccupant(World world, int slot, EntityId building)
        {
            ReadOnlySpan<EntityId> occupants = world.Rosters.Of(slot, RosterKind.Occupants);
            for (int i = 0; i < occupants.Length; i++)
            {
                EntityId unit = occupants[i];
                if (world.Harm.IsHarmable(unit) && world.Entities.Units.Get(unit).Inside == building)
                {
                    return unit;
                }
            }

            return EntityId.None;
        }

        // The focused hunter's prey: the shaman of FocusPreyTribe, or of FocusPreyTribeElse when the hunter is of
        // FocusPreyTribe.
        private static EntityId Shaman(World world, TribeId owner)
        {
            HunterRules r = world.Definitions.Source.Behaviour.Hunter;
            TribeId tribe = TribeId.FromRaw(owner.Raw == r.FocusPreyTribe ? r.FocusPreyTribeElse : r.FocusPreyTribe);
            EntityPool<UnitData> units = world.Entities.Units;
            for (int slot = 0; slot < units.HighWater; slot++)
            {
                if (units.IsAliveSlot(slot) && units.AtSlot(slot).Owner == tribe
                    && world.Definitions.Unit(units.AtSlot(slot).Definition).Role == UnitRole.Shaman && world.Harm.IsHarmable(units.IdAt(slot)))
                {
                    return units.IdAt(slot);
                }
            }

            return EntityId.None;
        }
    }
}
