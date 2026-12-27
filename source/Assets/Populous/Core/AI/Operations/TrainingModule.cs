using System;
using Populous.AI.Claims;
using Populous.AI.Knowledge;
using Populous.AI.Parameters;
using Populous.AI.Roster;
using Populous.AI.Tasks;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;

namespace Populous.AI.Operations
{
    /// <summary>
    /// The Training manager (plan F15.6b, design module <c>training</c>): every 4 turns it keeps the soldier mix. Until
    /// characters (F15.9) the mix is <c>soldierShare</c> percent of the people split by <see cref="ArmyMix.Weight"/> over the
    /// types the tribe can get (an available training building, the unit obtainable, not the shaman); only those with an own
    /// finished training building are trained now. A type short of its share sends
    /// free braves into its nearest training building (a Train task), never more than <c>maxTrainAtOnce</c> on the way or
    /// inside, never below <c>minBraves</c> braves, within the building's room.
    /// </summary>
    public sealed class TrainingModule : IAiModule
    {
        /// <summary>Its factory.</summary>
        public static readonly IAiModuleFactory Factory = new TrainingFactory();

        private readonly TribeAi _ai;
        private readonly int[] _have;
        private readonly int[] _building;
        private readonly bool[] _counted;
        private int _weightSum;
        private readonly EntityId[] _picked = new EntityId[16];

        private TrainingModule(TribeAi ai)
        {
            _ai = ai;
            _have = new int[ai.Shared.Content.UnitCount];
            _building = new int[ai.Shared.Content.UnitCount];
            _counted = new bool[ai.Shared.Content.UnitCount];
        }

        /// <inheritdoc />
        public AiModuleId Id => AiModuleId.Training;

        /// <inheritdoc />
        public int PeriodTurns => 4;

        /// <inheritdoc />
        public void Observe(in SimEvent simEvent, in AiContext context)
        {
        }

        /// <summary>Why the last think sent nobody to train (<see cref="AiWait.None"/> = it sent some). Diagnostics only.</summary>
        public AiWait Wait { get; private set; }

        /// <inheritdoc />
        public void Think(in AiContext context)
        {
            BaseLayout layout = _ai.Base;
            Wait = AiWait.NoBase;
            if (!layout.HasCentre)
            {
                return;
            }

            AiOperationsParameters ids = _ai.OperationsParameters;
            int types = Census(context, out int people, out int braves, out int inTraining);
            int room = context.Parameters.Get(ids.MaxTrainAtOnce) - inTraining;
            // One brave a hut stays a brave (huts stood empty, their braves trained away): the floor is minBraves or the huts,
            // whichever is more.
            int spare = braves - Math.Max(context.Parameters.Get(ids.MinBraves), HutCount(context));
            Wait = AiWait.FewUnits;
            if (room <= 0)
            {
                Wait = AiWait.AtLimit;
            }

            if (types == 0)
            {
                Wait = AiWait.Unavailable;
            }
            if (types == 0 || room <= 0 || spare <= 0)
            {
                return;
            }

            Wait = AiWait.Satisfied;

            int share = context.Parameters.Get(ids.SoldierShare);
            if (_ai.StrategyState.Active)
            {
                share = Math.Min(100, share * _ai.StrategyState.SoldierSharePercent / 100); // the strategist's directive
            }

            if (context.Ai.Ports.Construction is Ports.IBuildRequests construction && construction.GrowingFirst)
            {
                share = Math.Min(share, context.Parameters.Get(ids.CalmSoldierShare)); // growing first: a small army only
            }

            int soldiers = people * share / 100;
            for (int unit = 0; unit < _have.Length && room > 0 && spare > 0; unit++)
            {
                if (_building[unit] < 0)
                {
                    continue;
                }

                int weight = ArmyMix.Weight(context.View.Definitions.Unit(DefinitionIndex.FromInt(unit)).Role);
                int deficit = (soldiers * weight / Math.Max(1, _weightSum)) - _have[unit];
                if (deficit <= 0)
                {
                    continue;
                }

                EntityId building = context.View.Entities.Buildings.IdAt(_building[unit]);
                int send = Math.Min(Math.Min(deficit, room), Math.Min(spare, Math.Min(_picked.Length, FreeRoom(context, building))));
                int count = PickBraves(context, layout, building, send);
                if (count == 0)
                {
                    if (Wait == AiWait.Satisfied)
                    {
                        Wait = AiWait.FewUnits;
                    }

                    continue;
                }

                if (!context.Ai.TryCreateTask(AiTaskKind.Train, AiPriorityClass.Maintenance, AiTaskOriginKind.Module, Id.Value, out AiTaskId task))
                {
                    Wait = AiWait.NoTaskRoom;
                    return;
                }

                Wait = AiWait.None;

                ref AiTask created = ref context.Tasks.Get(task);
                created.TargetEntity = building;
                created.DefinitionId = unit;
                for (int i = 0; i < count; i++)
                {
                    context.Claims.TryClaim(_picked[i], ClaimOwner.ForTask(task));
                }

                room -= count;
                spare -= count;
            }
        }

        // The tribe's finished huts.
        private int HutCount(in AiContext context)
        {
            EntityPoolView<BuildingData> buildings = context.View.Entities.Buildings;
            int huts = 0;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (buildings.IsAliveSlot(slot) && buildings.Read(slot).Owner == context.Tribe && buildings.Read(slot).Phase == BuildingPhase.Active
                    && OwnUnits.IsHut(_ai.Shared.Content, context.View, buildings.IdAt(slot)))
                {
                    huts++;
                }
            }

            return huts;
        }

        /// <inheritdoc />
        public void OnTaskEnded(in AiTask task, in AiContext context)
        {
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
        }

        // Fills _have (people of each type, plus braves inside or on the way to its building) and _building (the trainable
        // types' building slot, else -1); returns how many types can be trained.
        private int Census(in AiContext context, out int people, out int braves, out int inTraining)
        {
            IWorldView view = context.View;
            AiContentIndex content = _ai.Shared.Content;
            Array.Clear(_have, 0, _have.Length);
            for (int i = 0; i < _building.Length; i++)
            {
                _building[i] = -1;
            }

            int types = 0;
            _weightSum = 0;
            EntityPoolView<BuildingData> buildings = view.Entities.Buildings;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (!buildings.IsAliveSlot(slot) || buildings.Read(slot).Owner != context.Tribe || buildings.Read(slot).Phase != BuildingPhase.Active)
                {
                    continue;
                }

                int unit = content.TrainsUnit(buildings.Read(slot).Definition.Value);
                if (unit < 0 || unit >= _building.Length || content.IsShaman(unit) || _ai.Capabilities.Unit(unit) == Obtainability.Cannot)
                {
                    continue;
                }

                if (_building[unit] < 0)
                {
                    types++;
                    _building[unit] = slot;
                }
            }

            // The share is split over every type the tribe can get, built or not: an early temple alone must not take the
            // whole soldier share (it trained preachers and spies for minutes before the first warrior).
            // Types with an own building count too (a level's building the tribe cannot place, a used-up building reward).
            Array.Clear(_counted, 0, _counted.Length);
            for (int unit = 0; unit < _building.Length; unit++)
            {
                if (_building[unit] >= 0)
                {
                    Count(view, unit);
                }
            }

            for (int b = 0; b < view.Definitions.BuildingCount; b++)
            {
                BuildingStats stats = view.Definitions.Building(DefinitionIndex.FromInt(b));
                int unit = content.TrainsUnit(b);
                if (unit >= 0 && unit < _counted.Length && !content.IsShaman(unit) && !stats.IsUpgradeStage && !stats.Has(BuildingRoles.LevelOnly)
                    && view.Tribes.IsAvailable(context.Tribe, DefinitionIndex.FromInt(b)) && _ai.Capabilities.Unit(unit) != Obtainability.Cannot)
                {
                    Count(view, unit);
                }
            }

            people = 0;
            braves = 0;
            inTraining = 0;
            OwnUnits own = context.Units;
            for (int i = 0; i < own.Count; i++)
            {
                ref readonly OwnUnit unit = ref own.At(i);
                people++;
                int definition = unit.Definition.Value;
                if (definition < _have.Length)
                {
                    _have[definition]++;
                }

                if (unit.Role != UnitRole.Brave)
                {
                    continue;
                }

                int trains = TrainingTarget(view, content, unit.Inside);
                if (trains >= 0 && trains < _have.Length)
                {
                    _have[trains]++;
                    inTraining++;
                }
                else if (unit.Place == OwnUnitPlace.Outside || unit.Place == OwnUnitPlace.Resting || unit.Place == OwnUnitPlace.InVehicle)
                {
                    braves++; // resting in a hut counts: an order brings it out
                }
            }

            inTraining += OnTheWay(context);
            return types;
        }

        // Adds a type's weight to the share's sum once.
        private void Count(IWorldView view, int unit)
        {
            if (!_counted[unit])
            {
                _counted[unit] = true;
                _weightSum += ArmyMix.Weight(view.Definitions.Unit(DefinitionIndex.FromInt(unit)).Role);
            }
        }

        // The unit the training building `inside` makes, or -1.
        private static int TrainingTarget(IWorldView view, AiContentIndex content, EntityId inside)
        {
            if (inside.IsNone || !view.Entities.Buildings.TryRead(inside, out int slot))
            {
                return -1;
            }

            return content.TrainsUnit(view.Entities.Buildings.Read(slot).Definition.Value);
        }

        // Braves held by live Train tasks that are still outside (counted once more in _have of their type).
        private int OnTheWay(in AiContext context)
        {
            AiTaskStore tasks = context.Tasks;
            int count = 0;
            for (int slot = 0; slot < tasks.Capacity; slot++)
            {
                if (tasks.IsUsed(slot) && tasks.At(slot).Kind == AiTaskKind.Train)
                {
                    int left = context.Claims.CountOf(ClaimOwner.ForTask(tasks.At(slot).Id));
                    count += left;
                    int unit = tasks.At(slot).DefinitionId;
                    if (unit >= 0 && unit < _have.Length)
                    {
                        _have[unit] += left;
                    }
                }
            }

            return count;
        }

        // Places left in a training building: its room less its occupants.
        private static int FreeRoom(in AiContext context, EntityId building)
        {
            IWorldView view = context.View;
            if (!view.Entities.Buildings.TryRead(building, out int slot))
            {
                return 0;
            }

            int room = view.Definitions.Building(view.Entities.Buildings.Read(slot).Definition).Definition.Room;
            EntityPoolView<UnitData> units = view.Entities.Units;
            for (int u = 0; u < units.HighWater && room > 0; u++)
            {
                if (units.IsAliveSlot(u) && units.Read(u).Inside == building)
                {
                    room--;
                }
            }

            return Math.Max(0, room - view.Entities.Buildings.Read(slot).OccupantsIncoming);
        }

        // Up to `wanted` free braves nearest to the building into _picked.
        private int PickBraves(in AiContext context, BaseLayout layout, EntityId building, int wanted)
        {
            IWorldView view = context.View;
            if (!TaskUnits.TryPosition(view, building, out WorldCoord at))
            {
                return 0;
            }

            OwnUnits own = context.Units;
            UnitQuery query = UnitQuery.Idle(UnitRoleMask.Brave, TaskUnits.RestingPenaltyUnits);
            int reach = layout.DefenceRadius * MapMetrics.UnitsPerCell;
            int count = 0;
            while (count < wanted)
            {
                int best = own.Nearest(in query, context.Claims, view.Map.Metrics, at, layout.Centre, reach, new ReadOnlySpan<EntityId>(_picked, 0, count));
                if (best < 0)
                {
                    break;
                }

                _picked[count++] = own.At(best).Id;
            }

            return count;
        }

        private sealed class TrainingFactory : IAiModuleFactory
        {
            public IAiModule Create(TribeAi ai) => new TrainingModule(ai);
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        public void WriteState(StateWriter writer)
        {
            writer.AddArray(_have);
            writer.AddArray(_building);
            writer.AddArray(_counted);
            writer.Add(_weightSum);
            writer.AddArray(_picked);
            writer.Add((byte)Wait);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        public void ReadState(StateReader reader)
        {
            // Per unit type: a save may have fewer (added to the content since).
            reader.ReadRows(_have.AsSpan(), 1);
            reader.ReadRows(_building.AsSpan(), 1);
            reader.ReadRows(_counted.AsSpan(), 1);
            _weightSum = reader.ReadInt();
            reader.ReadArray(_picked.AsSpan());
            Wait = (Populous.AI.AiWait)reader.ReadByte();
        }
    }
}
