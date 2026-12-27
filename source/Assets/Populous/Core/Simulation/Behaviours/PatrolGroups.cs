using System;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Movement;
using Populous.Simulation.Spatial;

namespace Populous.Simulation.Behaviours
{
    /// <summary>
    /// How patrollers come to walk together (research Movement §6): people of one kind who meet on the way to the same post
    /// walk on as a formation. A walker joins a formation near it that heads its way, else makes one with a walker beside it,
    /// the one nearest the post in front. The orders that send a group at once form it themselves (<c>MoveHandler</c>). [P]
    /// Same post, where the original only compares headings.
    /// </summary>
    internal static class PatrolGroups
    {
        /// <summary>A formation is near within this many world units on both axes (0x838).</summary>
        public const int NearUnits = 2103;

        /// <summary>Its heading and the walker's differ by at most this many steps (0x71).</summary>
        public const int HeadingSteps = 112;

        /// <summary>A joiner's place may be this much farther from the post than the joiner, world units (0x41).</summary>
        public const int BehindUnits = 64;

        /// <summary>Partners are looked for in the round cell rings 0 … this.</summary>
        public const int PartnerRings = 3;

        /// <summary>Puts the walking patroller <paramref name="id"/> in a formation; false when it finds no company.</summary>
        public static bool TryJoin(World world, EntityId id, ref UnitData unit, long tick)
        {
            if (!IsFree(in unit) || world.Definitions.UnitMovement(unit.Definition).Domain != Data.Definitions.MovementDomain.Land)
            {
                return false;
            }

            Formations formations = world.Formations;
            for (int f = 0; f < formations.HighWater; f++)
            {
                if (Fits(world, f, in unit) && formations.Add(f, id, ref unit.Movement))
                {
                    unit.Movement.CruiseSpeed = formations.Pace(f) / 2; // until the formation's next turn sets its speed
                    unit.Movement.Speed = unit.Movement.CruiseSpeed;
                    return true;
                }
            }

            EntityId lead = id;
            if (Company(world, in unit, -1, ref lead) < 2)
            {
                return false;
            }

            MovementStats stats = world.Definitions.UnitMovement(unit.Definition);
            int pace = (int)((long)stats.BaseSpeed * stats.Profile.GroupPaceNumerator / 16);
            ref UnitData first = ref world.Entities.Units.Get(lead);
            int made = formations.Create(first.Movement.Goal, pace, tick);
            if (made < 0)
            {
                return false;
            }

            formations.Add(made, lead, ref first.Movement);
            Company(world, in unit, made, ref lead); // and everyone who was counted
            return true;
        }

        // An active formation of the same kind of people on patrol to the same post, near, heading the same way, with a free place
        // that is not much farther from the post than the walker is.
        private static bool Fits(World world, int f, in UnitData unit)
        {
            Formations formations = world.Formations;
            EntityId first = formations.IsAlive(f) ? formations.MemberAt(f, 0) : EntityId.None;
            if (first.Kind != EntityKind.Unit || !world.Entities.Units.IsAlive(first))
            {
                return false;
            }

            ref UnitData lead = ref world.Entities.Units.Get(first);
            if (!GoesAlong(in lead, in unit))
            {
                return false;
            }

            MapMetrics map = world.Map.Metrics;
            if (!formations.IsActive(f))
            {
                return IdleMoves.WithinBox(world, lead.Transform.Position, unit.Transform.Position, NearUnits) && SameWay(in lead, in unit);
            }

            int place = formations.CountOf(f);
            return place < Formations.MaxPlaces && IdleMoves.WithinBox(world, formations.Position(f), unit.Transform.Position, NearUnits)
                && Math.Abs(formations.Heading(f).DeltaTo(unit.Movement.MoveHeading)) <= HeadingSteps
                && map.DistanceUnits(formations.PlaceOf(f, place, map), unit.Activity.Point)
                    - map.DistanceUnits(unit.Transform.Position, unit.Activity.Point) <= BehindUnits;
        }

        // The free patrollers round the walker that go its way, itself included: how many, and the one nearest the post as `lead`;
        // or, with a formation, they are put in it.
        private static int Company(World world, in UnitData unit, int formation, ref EntityId lead)
        {
            MapMetrics map = world.Map.Metrics;
            EntityPool<UnitData> units = world.Entities.Units;
            SpatialIndex index = world.Entities.UnitIndex;
            CellCoord centre = map.CellOf(unit.Transform.Position);
            int found = 0;
            int best = int.MaxValue;
            for (int dz = -PartnerRings; dz <= PartnerRings; dz++)
            {
                for (int dx = -PartnerRings; dx <= PartnerRings; dx++)
                {
                    if ((dx * dx) + (dz * dz) >= (PartnerRings + 1) * (PartnerRings + 1))
                    {
                        continue;
                    }

                    int cell = map.CellIndex(map.WrapCell(centre.X + dx, centre.Z + dz));
                    for (int slot = index.First(cell); slot != SpatialIndex.None; slot = index.Next(slot))
                    {
                        ref UnitData other = ref units.AtSlot(slot);
                        if (!IsFree(in other) || !GoesAlong(in other, in unit) || !SameWay(in other, in unit))
                        {
                            continue;
                        }

                        found++;
                        if (formation >= 0)
                        {
                            world.Formations.Add(formation, units.IdAt(slot), ref other.Movement); // full: the rest walk on alone
                            continue;
                        }

                        int distance = map.DistanceUnits(other.Transform.Position, unit.Activity.Point);
                        EntityId otherId = units.IdAt(slot);
                        if (distance < best || (distance == best && otherId.Index < lead.Index))
                        {
                            best = distance;
                            lead = otherId;
                        }
                    }
                }
            }

            return found;
        }

        private static bool IsFree(in UnitData unit) =>
            unit.Activity.Kind == ActivityKinds.Patrol && unit.Movement.Formation == 0 && unit.Movement.IsMoving
            && unit.Movement.Status == MoveStatus.Following;

        private static bool GoesAlong(in UnitData other, in UnitData unit) =>
            other.Activity.Kind == ActivityKinds.Patrol && other.Owner == unit.Owner && other.Definition == unit.Definition
            && other.Activity.Point == unit.Activity.Point;

        private static bool SameWay(in UnitData other, in UnitData unit) =>
            Math.Abs(other.Movement.MoveHeading.DeltaTo(unit.Movement.MoveHeading)) <= HeadingSteps;
    }
}
