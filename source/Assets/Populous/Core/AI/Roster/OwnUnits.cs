using System;
using Populous.AI.Claims;
using Populous.AI.Knowledge;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Buildings;
using Populous.Simulation.Entities;
using Populous.Simulation.Units;

namespace Populous.AI.Roster
{
    /// <summary>
    /// The tribe's own units, read once per tick (first use) in pool order: every manager picks from here with one availability
    /// policy (<see cref="UnitQuery"/>) instead of scanning the unit pool with its own rules. Dead or dying units
    /// (<see cref="LifeMachine.CanTakeOrders"/>) and souls are left out. Derived state: not hashed.
    /// </summary>
    public sealed class OwnUnits
    {
        private OwnUnit[] _units = new OwnUnit[64];
        private long _tick = long.MinValue;

        /// <summary>Units listed.</summary>
        public int Count { get; private set; }

        /// <summary>Braves listed (outside, housed or aboard).</summary>
        public int Braves { get; private set; }

        /// <summary>Braves resting in own huts.</summary>
        public int BravesResting { get; private set; }

        /// <summary>Hut keepers (<see cref="OwnUnit.HutKeeper"/>): braves no manager but defence in danger takes.</summary>
        public int HutKeepers { get; private set; }

        /// <summary>The unit at <paramref name="index"/> (0 ≤ index &lt; <see cref="Count"/>).</summary>
        public ref readonly OwnUnit At(int index) => ref _units[index];

        /// <summary>Forgets the last read, so the next <see cref="Refresh"/> reads again even within the same tick.</summary>
        public void Invalidate() => _tick = long.MinValue;

        /// <summary>Reads the tribe's units unless they were read at <paramref name="tick"/> already.</summary>
        public void Refresh(long tick, TribeId tribe, IWorldView view, AiContentIndex content)
        {
            if (tick == _tick)
            {
                return;
            }

            _tick = tick;
            Count = Braves = BravesResting = HutKeepers = 0;
            EntityPoolView<UnitData> units = view.Entities.Units;
            var pieces = view.Definitions.Content;
            for (int slot = 0; slot < units.HighWater; slot++)
            {
                if (!units.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly UnitData unit = ref units.Read(slot);
                if (unit.Owner != tribe || !LifeMachine.CanTakeOrders(in unit) || (pieces != null && pieces.IsSoul(in unit)))
                {
                    continue;
                }

                EntityId id = units.IdAt(slot);
                UnitRole role = view.Definitions.Unit(unit.Definition).Role;
                OwnUnitPlace place = OwnUnitPlace.Outside;
                EntityId inside = EntityId.None;
                if (unit.InVehicle)
                {
                    place = OwnUnitPlace.InVehicle;
                }
                else if (unit.InBuilding)
                {
                    inside = unit.Inside;
                    place = IsHut(content, view, inside) ? OwnUnitPlace.Resting : OwnUnitPlace.Housed;
                }

                bool keeper = place == OwnUnitPlace.Resting && role == UnitRole.Brave && IsKeeper(view, id, inside);
                if (role == UnitRole.Brave)
                {
                    Braves++;
                    if (place == OwnUnitPlace.Resting)
                    {
                        BravesResting++;
                    }

                    if (keeper)
                    {
                        HutKeepers++;
                    }
                }

                if (Count == _units.Length)
                {
                    Array.Resize(ref _units, _units.Length * 2);
                }

                bool hasOrders = view.OrderQueues.Count(slot) != 0;
                _units[Count++] = new OwnUnit(id, slot, unit.Definition, role, unit.Transform.Position, place, inside, hasOrders,
                    unit.CarriedWood, keeper, Operations.TaskUnits.IsPanicking(in unit));
            }
        }

        /// <summary>Units of <paramref name="roles"/> listed (any place).</summary>
        public int CountOf(UnitRoleMask roles)
        {
            int n = 0;
            for (int i = 0; i < Count; i++)
            {
                if (UnitRoles.Has(roles, _units[i].Role))
                {
                    n++;
                }
            }

            return n;
        }

        /// <summary>True when the unit at <paramref name="index"/> may be taken under <paramref name="query"/>.</summary>
        public bool Matches(int index, in UnitQuery query, UnitClaims claims)
        {
            ref readonly OwnUnit unit = ref _units[index];
            return UnitRoles.Has(query.Roles, unit.Role)
                && (unit.Place == OwnUnitPlace.Outside || (unit.Place == OwnUnitPlace.Resting && query.Resting))
                && (!unit.HutKeeper || query.Keepers)
                && !unit.Panicking
                && (!unit.HasOrders || query.Busy)
                && (unit.CarriedWood == 0 || query.WoodCarriers)
                && claims.IsFree(unit.Id);
        }

        /// <summary>
        /// Index of the unit nearest <paramref name="at"/> that <see cref="Matches"/>, within <paramref name="reachUnits"/>
        /// of <paramref name="centre"/> (≤ 0: none, like a radius-0 base check; callers check the base has a centre) and
        /// not in <paramref name="exclude"/>; resting units rank
        /// <see cref="UnitQuery.RestingPenalty"/> farther. -1 when none (first in pool order on ties).
        /// </summary>
        public int Nearest(in UnitQuery query, UnitClaims claims, MapMetrics metrics, WorldCoord at, WorldCoord centre, int reachUnits,
            ReadOnlySpan<EntityId> exclude)
        {
            int best = -1;
            if (reachUnits <= 0)
            {
                return best;
            }

            long bestDistance = long.MaxValue;
            for (int i = 0; i < Count; i++)
            {
                ref readonly OwnUnit unit = ref _units[i];
                if (!Matches(i, in query, claims) || !metrics.IsWithinUnits(centre, unit.Position, reachUnits)
                    || Contains(exclude, unit.Id))
                {
                    continue;
                }

                long distance = metrics.DistanceUnits(unit.Position, at);
                if (unit.Place == OwnUnitPlace.Resting)
                {
                    distance += query.RestingPenalty;
                }

                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = i;
                }
            }

            return best;
        }

        /// <summary>True when <paramref name="building"/> is a building whose AI role is Housing.</summary>
        public static bool IsHut(AiContentIndex content, IWorldView view, EntityId building)
        {
            if (!view.Entities.Buildings.TryRead(building, out int slot))
            {
                return false;
            }

            int definition = view.Entities.Buildings.Read(slot).Definition.Value;
            return definition < content.BuildingCount && (content.Building(definition).Roles & AiRoles.Housing) != 0;
        }

        /// <summary>True when <paramref name="id"/> is in <paramref name="list"/>.</summary>
        public static bool Contains(ReadOnlySpan<EntityId> list, EntityId id)
        {
            for (int i = 0; i < list.Length; i++)
            {
                if (list[i] == id)
                {
                    return true;
                }
            }

            return false;
        }

        // The first brave on the hut's roster keeps it: one per hut, the same whoever asks.
        private static bool IsKeeper(IWorldView view, EntityId id, EntityId hut)
        {
            if (!view.Entities.Buildings.TryRead(hut, out int building))
            {
                return false;
            }

            ReadOnlySpan<EntityId> occupants = view.Rosters.Of(building, RosterKind.Occupants);
            for (int i = 0; i < occupants.Length; i++)
            {
                if (view.Entities.Units.TryRead(occupants[i], out int slot)
                    && view.Definitions.Unit(view.Entities.Units.Read(slot).Definition).Role == UnitRole.Brave)
                {
                    return occupants[i] == id;
                }
            }

            return false;
        }
    }
}
