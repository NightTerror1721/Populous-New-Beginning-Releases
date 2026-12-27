using System;
using Populous.AI.Claims;
using Populous.AI.Influence;
using Populous.AI.Parameters;
using Populous.AI.Roster;
using Populous.AI.Tasks;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Buildings;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Spells;

namespace Populous.AI.Operations
{
    /// <summary>
    /// The Economy manager (plan F15.5, design module <c>economy</c>): every 8 turns it looks at the tribe's people once and
    /// keeps them useful. Units idle for <c>idleTolerance</c> outside the base walk back (BringBack just outside the build
    /// radius, FetchLost beyond the defence radius); braves fill huts up to <c>housingShare</c> (idle braves also go in on
    /// their own, as for every player) and idle soldiers take the free seats (<c>housedSoldiers</c>); idle braves worship at
    /// known open sites and the shaman converts wildmen within <c>convertRadius</c>. Units it picks are claimed by the task.
    /// Taking people out of huts (Unhouse) comes with the Wood manager, which needs the workers.
    /// </summary>
    public sealed partial class EconomyModule : IAiModule, Ports.IEconomyFacts, IAiCastAim
    {
        /// <summary>Its factory.</summary>
        public static readonly IAiModuleFactory Factory = new EconomyFactory();

        /// <summary>Most units one return or housing task takes.</summary>
        public const int Batch = 64;

        /// <summary>Danger share (threat / (threat + own influence)) from which a hut gets nobody new.</summary>
        public const int HutDangerPercent = 50;

        /// <summary>AI turns between two conversion casts (the spell keeps converting for a while).</summary>
        public const int ConvertPauseTurns = 24;

        private readonly TribeAi _ai;
        private readonly EntityId[] _fetch = new EntityId[Batch];
        private readonly EntityId[] _back = new EntityId[Batch];
        private readonly EntityId[] _braves = new EntityId[Batch];
        private readonly EntityId[] _soldiers = new EntityId[Batch];
        private readonly EntityId[] _targeted = new EntityId[AiTaskStore.DefaultCapacity];
        private int _fetchCount;
        private int _backCount;
        private int _braveCount;
        private int _soldierCount;
        private readonly EntityId[] _hutSoldiers = new EntityId[MaxEscort];
        private int _hutSoldierCount;
        private readonly EntityId[] _hutBraves = new EntityId[MaxHutBraves];
        private int _hutBraveCount;

        /// <summary>Most braves resting in huts that may top up a worship trip per think.</summary>
        public const int MaxHutBraves = 8;
        private int _escortPost; // the worship escort's defence post (0 = none)
        private int _bravesTotal;
        private int _bravesHoused;
        private EntityId _shaman;
        private int _shamanValue;
        private int _braveValue;
        private long[] _idleSince = Array.Empty<long>();
        private ulong[] _idleUnit = Array.Empty<ulong>();
        private bool[] _tracked = Array.Empty<bool>();

        private EconomyModule(TribeAi ai) => _ai = ai;

        /// <summary>Own braves counted at the last think (outside or housed).</summary>
        public int BravesTotal => _bravesTotal;

        /// <inheritdoc />
        public AiModuleId Id => AiModuleId.Economy;

        /// <inheritdoc />
        public int PeriodTurns => 8;

        /// <inheritdoc />
        public void Observe(in SimEvent simEvent, in AiContext context)
        {
            // The convert cast happened (a regained charge could hide the spent one): mark the running conversion done.
            if (simEvent.Kind == Casting.Cast && simEvent.A == context.Tribe.Raw && _convertSpell >= 0 && simEvent.B == _convertSpell)
            {
                AiTaskStore tasks = context.Tasks;
                for (int slot = 0; slot < tasks.Capacity; slot++)
                {
                    if (tasks.IsUsed(slot) && tasks.At(slot).Kind == AiTaskKind.ConvertWild && tasks.At(slot).Status == AiTaskStatus.Running)
                    {
                        tasks.At(slot).Phase = CastTaskHandler.CastPhase;
                    }
                }
            }
        }

        /// <inheritdoc />
        public void Think(in AiContext context)
        {
            BaseLayout layout = _ai.Base;
            if (!layout.HasCentre)
            {
                return;
            }

            AiOperationsParameters ids = _ai.OperationsParameters;
            ScanPeople(context, layout, context.Parameters.Get(ids.IdleTolerance));
            DiscoverSites(context);
            if (context.Parameters.Get(ids.FetchLost) != 0)
            {
                SendBack(context, AiTaskKind.FetchLost, _fetch, _fetchCount, layout);
            }

            SendBack(context, AiTaskKind.BringBack, _back, _backCount, layout);
            PlanConversion(context, layout);
            PlanWorship(context, layout);
            PlanHousing(context, layout);
        }

        /// <inheritdoc />
        public void OnTaskEnded(in AiTask task, in AiContext context)
        {
            if (task.Kind == AiTaskKind.ConvertWild && task.Status == AiTaskStatus.Succeeded)
            {
                _nextConvertTurn = context.Turn + ConvertPauseTurns;
            }

            if (task.Kind == AiTaskKind.Worship)
            {
                WorshipEnded(task, context);
                if (_escortPost != 0)
                {
                    _ai.Ports.Posts?.RemovePost(context, _escortPost); // its units are free again
                    _escortPost = 0;
                }
            }
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            for (int i = 0; i < _idleUnit.Length; i++)
            {
                if (_idleUnit[i] != 0)
                {
                    hasher.Add(i);
                    hasher.Add(_idleUnit[i]);
                    hasher.Add(_idleSince[i]);
                }
            }

            for (int i = 0; i < _knownSite.Length; i++)
            {
                hasher.Add(_knownSite[i]);
                hasher.Add(_siteRetryTick[i]);
            }

            hasher.Add(_nextConvertTurn);
            hasher.Add(_escortPost);
            hasher.Add(_peakPeople);
            hasher.Add(_convertWanted);
            hasher.Add(_wildKnown);
            hasher.Add(_needsPeople);
            hasher.Add(_wildMemoryCount);
            for (int m = 0; m < _wildMemoryCount; m++)
            {
                hasher.Add(_wildMemory[m].RawX);
                hasher.Add(_wildMemory[m].RawZ);
                hasher.Add(_wildMemoryTick[m]);
                hasher.Add(_wildMemoryWeight[m]);
            }
        }

        // One pass over the tribe's units: hut counts, the shaman, and who has been idle long enough, by where they stand.
        private void ScanPeople(in AiContext context, BaseLayout layout, int tolerance)
        {
            IWorldView view = context.View;
            Grow(view.Entities.Units.HighWater);
            MapMetrics metrics = view.Map.Metrics;
            OwnUnits own = context.Units;
            _fetchCount = _backCount = _braveCount = _soldierCount = _hutSoldierCount = _hutBraveCount = 0;
            _bravesTotal = own.Braves;
            _bravesHoused = own.BravesResting;
            _shaman = EntityId.None;
            Array.Clear(_tracked, 0, _tracked.Length);
            for (int i = 0; i < own.Count; i++)
            {
                ref readonly OwnUnit unit = ref own.At(i);
                EntityId id = unit.Id;
                int slot = unit.Slot;
                UnitRole role = unit.Role;
                if (role == UnitRole.Shaman)
                {
                    _shaman = id;
                    _shamanValue = context.Valuation.UnitValue(unit.Definition.Value);
                    continue;
                }

                if (role == UnitRole.Brave)
                {
                    _braveValue = context.Valuation.UnitValue(unit.Definition.Value);
                    if (unit.Place == OwnUnitPlace.Resting && context.Claims.IsFree(id) && !unit.HasOrders && !unit.HutKeeper)
                    {
                        Add(_hutBraves, ref _hutBraveCount, id); // may top up a worship trip
                    }
                }

                if (unit.Place == OwnUnitPlace.Resting && UnitRoles.Has(UnitRoleMask.Soldiers, role) && context.Claims.IsFree(id))
                {
                    Add(_hutSoldiers, ref _hutSoldierCount, id); // housed soldiers may escort a worship
                }

                if (!unit.IsIdleOutside)
                {
                    continue;
                }

                _tracked[slot] = true;
                if (_idleUnit[slot] != id.Raw)
                {
                    _idleUnit[slot] = id.Raw;
                    _idleSince[slot] = context.Tick;
                }

                if (context.Tick - _idleSince[slot] < tolerance || role > UnitRole.Firewarrior || !context.Claims.IsFree(id))
                {
                    continue;
                }

                WorldCoord at = unit.Position;
                bool central = layout.IsWithin(metrics, at, layout.BuildRadius);
                if (!central && !Populous.AI.Squads.SquadRunner.CanWalk(context, at, layout.Centre))
                {
                    continue; // on other land: a walk home would only stand it lost (state 33); a ferry is the transport's job
                }

                if (!central && !layout.IsInBase(metrics, at))
                {
                    Add(_fetch, ref _fetchCount, id);
                }
                else if (!central && layout.IsWithin(metrics, at, layout.DefenceRadius))
                {
                    Add(_back, ref _backCount, id);
                }
                else if (role == UnitRole.Brave)
                {
                    Add(_braves, ref _braveCount, id);
                }
                else
                {
                    Add(_soldiers, ref _soldierCount, id);
                }
            }

            for (int slot = 0; slot < _idleUnit.Length; slot++)
            {
                if (!_tracked[slot])
                {
                    _idleUnit[slot] = 0; // not an own unit standing idle outside: its idle time starts again
                }
            }
        }

        private void SendBack(in AiContext context, AiTaskKind kind, EntityId[] units, int count, BaseLayout layout)
        {
            if (count == 0 || !context.Ai.TryCreateTask(kind, AiPriorityClass.Maintenance, AiTaskOriginKind.Module, Id.Value, out AiTaskId task))
            {
                return;
            }

            ref AiTask back = ref context.Tasks.Get(task);
            back.TargetPoint = layout.Centre;
            back.ArriveCells = layout.BuildRadius;
            Claim(context, task, units, 0, count);
            for (int i = 0; i < count; i++)
            {
                // Its idle time starts again: one that cannot walk back (no path) stops at once and is let go, and was sent
                // again every turn (official-map runs 2026-12-11: thousands of identical moves); now every idleTolerance.
                if (context.View.Entities.Units.TryRead(units[i], out int slot) && slot < _idleSince.Length)
                {
                    _idleSince[slot] = context.Tick;
                }
            }
        }

        // Fills free hut seats: braves while the housed share is under housingShare, then idle soldiers (housedSoldiers).
        private void PlanHousing(in AiContext context, BaseLayout layout)
        {
            AiOperationsParameters ids = _ai.OperationsParameters;
            int share = context.Parameters.Get(ids.HousingShare);
            bool soldiers = (HousedSoldiers)context.Parameters.Get(ids.HousedSoldiers) != HousedSoldiers.None;
            if (_braveCount == 0 && (!soldiers || _soldierCount == 0))
            {
                return;
            }

            int targeted = CollectTargets(context, AiTaskKind.House, _targeted);
            IWorldView view = context.View;
            EntityPoolView<BuildingData> buildings = view.Entities.Buildings;

            // Pass 0: every upgradable hut with no brave inside gets one first (a soldier leaves a full one), whatever the
            // share: only braves fetch the next level's wood (HutUpgrade.WorksForHut), and a hut of soldiers sat at 100 % for
            // ever (a spy and two preachers in a hut that never upgraded). Pass 1: the share and the soldiers.
            for (int pass = 0; pass < 2; pass++)
            {
                for (int slot = 0; slot < buildings.HighWater; slot++)
                {
                    if (!buildings.IsAliveSlot(slot))
                    {
                        continue;
                    }

                    ref readonly BuildingData building = ref buildings.Read(slot);
                    EntityId hut = buildings.IdAt(slot);
                    if (building.Owner != context.Tribe || building.Phase != BuildingPhase.Active || !IsHut(view, hut) || InDanger(context, building.Transform.Position)
                        || Array.IndexOf(_targeted, hut, 0, targeted) >= 0)
                    {
                        continue;
                    }

                    bool needsBrave = Upgradable(view, in building) && !HasBraveInside(view, slot);
                    int room = HutOccupancy.FreeRoom(view, hut) - (FetchesWood(view, in building) ? 1 : 0);
                    int braves = 0;
                    int soldiersIn = 0;
                    if (pass == 0)
                    {
                        if (!needsBrave || _braveCount == 0)
                        {
                            continue;
                        }

                        if (room <= 0)
                        {
                            SwapOutSoldier(context, slot);
                            continue;
                        }

                        braves = 1;
                    }
                    else
                    {
                        while (braves < room && braves < _braveCount && (long)(_bravesHoused + braves) * 100 < (long)share * _bravesTotal)
                        {
                            braves++;
                        }

                        int braveSeat = 0; // a local, not ?: after a computed operand (IL2CPP)
                        if (needsBrave && braves == 0)
                        {
                            braveSeat = 1;
                        }

                        soldiersIn = soldiers ? Math.Max(0, Math.Min(room - braves - braveSeat, _soldierCount)) : 0;
                    }

                    if (braves + soldiersIn <= 0)
                    {
                        continue;
                    }

                    if (!context.Ai.TryCreateTask(AiTaskKind.House, AiPriorityClass.Maintenance, AiTaskOriginKind.Module, Id.Value, out AiTaskId task))
                    {
                        return;
                    }

                    context.Tasks.Get(task).TargetEntity = hut;
                    if (targeted < _targeted.Length)
                    {
                        _targeted[targeted++] = hut;
                    }

                    _braveCount -= braves;
                    _soldierCount -= soldiersIn;
                    _bravesHoused += braves;
                    Claim(context, task, _braves, _braveCount, braves);
                    Claim(context, task, _soldiers, _soldierCount, soldiersIn);
                    if (_braveCount == 0 && (!soldiers || _soldierCount == 0))
                    {
                        return;
                    }
                }
            }
        }

        private static bool Upgradable(IWorldView view, in BuildingData hut)
        {
            BuildingDefinition definition = view.Definitions.Building(hut.Definition).Definition;
            return !string.IsNullOrEmpty(definition.UpgradeTo) && definition.UpgradeTurns > 0;
        }

        private static bool HasBraveInside(IWorldView view, int hutSlot)
        {
            ReadOnlySpan<EntityId> occupants = view.Rosters.Of(hutSlot, RosterKind.Occupants);
            for (int i = 0; i < occupants.Length; i++)
            {
                if (view.Entities.Units.TryRead(occupants[i], out int slot)
                    && view.Definitions.Unit(view.Entities.Units.Read(slot).Definition).Role == UnitRole.Brave)
                {
                    return true;
                }
            }

            return false;
        }

        // One unclaimed soldier leaves a full hut with no brave, so a brave can take the seat (next think).
        private void SwapOutSoldier(in AiContext context, int hutSlot)
        {
            ReadOnlySpan<EntityId> occupants = context.View.Rosters.Of(hutSlot, RosterKind.Occupants);
            for (int i = 0; i < occupants.Length; i++)
            {
                if (!context.Claims.IsFree(occupants[i]))
                {
                    continue;
                }

                if (context.Ai.TryCreateTask(AiTaskKind.Unhouse, AiPriorityClass.Maintenance, AiTaskOriginKind.Module, Id.Value, out AiTaskId task))
                {
                    context.Claims.TryClaim(occupants[i], ClaimOwner.ForTask(task));
                }

                return;
            }
        }

        // A hut far enough in its upgrade sends an occupant out for the next level's wood (HousingWork,
        // upgradeFetchFromPercent): its seat is kept for it. Filled by someone else, the fetcher came back to a full hut with
        // its load and the level never came (huts sat at 100 % for minutes and never upgraded).
        internal static bool FetchesWood(IWorldView view, in BuildingData hut)
        {
            BuildingDefinition definition = view.Definitions.Building(hut.Definition).Definition;
            return !string.IsNullOrEmpty(definition.UpgradeTo) && definition.UpgradeTurns > 0
                && (long)hut.UpgradeProgress * 100 >= (long)definition.UpgradeTurns * view.Definitions.Source.Economy.Huts.UpgradeFetchFromPercent;
        }

        private bool IsHut(IWorldView view, EntityId building) => OwnUnits.IsHut(_ai.Shared.Content, view, building);

        /// <summary>Share of danger at a place: threat / (threat + own influence), in percent.</summary>
        internal static int DangerPercent(in AiContext context, WorldCoord position)
        {
            int index = context.Map.CoarseIndex(position);
            long threat = context.Influence.UnsafeAt(index);
            if (threat <= 0)
            {
                return 0;
            }

            long own = Math.Max(0, context.Influence.At(InfluenceLayer.Own, index));
            return (int)(threat * 100 / (threat + own));
        }

        // A hut where the enemy's threat outweighs our own presence: its occupants would be hurt with it.
        private static bool InDanger(in AiContext context, WorldCoord position) => DangerPercent(context, position) >= HutDangerPercent;

        // Targets of the live tasks of kind, into buffer; returns how many (one pass over the store).
        private static int CollectTargets(in AiContext context, AiTaskKind kind, EntityId[] buffer)
        {
            AiTaskStore tasks = context.Tasks;
            int count = 0;
            for (int slot = 0; slot < tasks.Capacity && count < buffer.Length; slot++)
            {
                if (tasks.IsUsed(slot) && tasks.At(slot).Kind == kind)
                {
                    buffer[count++] = tasks.At(slot).TargetEntity;
                }
            }

            return count;
        }

        private static bool HasLive(in AiContext context, AiTaskKind kind)
        {
            AiTaskStore tasks = context.Tasks;
            for (int slot = 0; slot < tasks.Capacity; slot++)
            {
                if (tasks.IsUsed(slot) && tasks.At(slot).Kind == kind)
                {
                    return true;
                }
            }

            return false;
        }

        private static void Claim(in AiContext context, AiTaskId task, EntityId[] units, int from, int count)
        {
            ClaimOwner owner = ClaimOwner.ForTask(task);
            for (int i = from; i < from + count; i++)
            {
                context.Claims.TryClaim(units[i], owner);
            }
        }

        private static void Add(EntityId[] list, ref int count, EntityId id)
        {
            if (count < list.Length)
            {
                list[count++] = id;
            }
        }

        private void Grow(int highWater)
        {
            if (_idleUnit.Length >= highWater)
            {
                return;
            }

            int size = Math.Max(highWater, _idleUnit.Length * 2);
            Array.Resize(ref _idleUnit, size);
            Array.Resize(ref _idleSince, size);
            Array.Resize(ref _tracked, size);
        }

        private sealed class EconomyFactory : IAiModuleFactory
        {
            public IAiModule Create(TribeAi ai) => new EconomyModule(ai);
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        public void WriteState(StateWriter writer)
        {
            writer.AddArray(_fetch);
            writer.AddArray(_back);
            writer.AddArray(_braves);
            writer.AddArray(_soldiers);
            writer.AddArray(_targeted);
            writer.Add(_fetchCount);
            writer.Add(_backCount);
            writer.Add(_braveCount);
            writer.Add(_soldierCount);
            writer.AddArray(_hutSoldiers);
            writer.Add(_hutSoldierCount);
            writer.AddArray(_hutBraves);
            writer.Add(_hutBraveCount);
            writer.Add(_escortPost);
            writer.Add(_bravesTotal);
            writer.Add(_bravesHoused);
            writer.Add(_shaman);
            writer.Add(_shamanValue);
            writer.Add(_braveValue);
            writer.AddArray(_idleSince);
            writer.AddArray(_idleUnit);
            writer.AddArray(_tracked);
            writer.Add(_wild.Length);
            for (int i = 0; i < _wild.Length; i++)
            {
                writer.Add(_wild[i]);
            }

            writer.AddArray(_wildWeight);
            writer.Add(_wildMemory.Length);
            for (int i = 0; i < _wildMemory.Length; i++)
            {
                writer.Add(_wildMemory[i]);
            }

            writer.AddArray(_wildMemoryTick);
            writer.AddArray(_wildMemoryWeight);
            writer.Add(_wildMemoryCount);
            writer.Add(_wildKnown);
            writer.Add(_needsPeople);
            writer.Add(_convertWanted);
            writer.Add(_peakPeople);
            writer.AddArray(_knownSite);
            writer.AddArray(_siteRetryTick);
            writer.Add(_enemyBases.Length);
            for (int i = 0; i < _enemyBases.Length; i++)
            {
                writer.Add(_enemyBases[i]);
            }

            writer.AddArray(_worshippers);
            writer.Add(_convertSpell);
            writer.Add(_nextConvertTurn);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        public void ReadState(StateReader reader)
        {
            reader.ReadArray(_fetch.AsSpan());
            reader.ReadArray(_back.AsSpan());
            reader.ReadArray(_braves.AsSpan());
            reader.ReadArray(_soldiers.AsSpan());
            reader.ReadArray(_targeted.AsSpan());
            _fetchCount = reader.ReadInt();
            _backCount = reader.ReadInt();
            _braveCount = reader.ReadInt();
            _soldierCount = reader.ReadInt();
            reader.ReadArray(_hutSoldiers.AsSpan());
            _hutSoldierCount = reader.ReadInt();
            reader.ReadArray(_hutBraves.AsSpan());
            _hutBraveCount = reader.ReadInt();
            _escortPost = reader.ReadInt();
            _bravesTotal = reader.ReadInt();
            _bravesHoused = reader.ReadInt();
            _shaman = reader.ReadEntityId();
            _shamanValue = reader.ReadInt();
            _braveValue = reader.ReadInt();
            reader.ReadArray(ref _idleSince, 1 << 24);
            reader.ReadArray(ref _idleUnit, 1 << 24);
            reader.ReadArray(ref _tracked, 1 << 24);
            reader.ExpectCount(_wild.Length);
            for (int i = 0; i < _wild.Length; i++)
            {
                _wild[i] = reader.ReadWorldCoord();
            }

            reader.ReadArray(_wildWeight.AsSpan());
            reader.ExpectCount(_wildMemory.Length);
            for (int i = 0; i < _wildMemory.Length; i++)
            {
                _wildMemory[i] = reader.ReadWorldCoord();
            }

            reader.ReadArray(_wildMemoryTick.AsSpan());
            reader.ReadArray(_wildMemoryWeight.AsSpan());
            _wildMemoryCount = reader.ReadInt();
            _wildKnown = reader.ReadBool();
            _needsPeople = reader.ReadBool();
            _convertWanted = reader.ReadBool();
            _peakPeople = reader.ReadInt();
            reader.ReadArray(ref _knownSite, 1 << 24);
            reader.ReadArray(ref _siteRetryTick, 1 << 24);
            reader.ExpectCount(_enemyBases.Length);
            for (int i = 0; i < _enemyBases.Length; i++)
            {
                _enemyBases[i] = reader.ReadWorldCoord();
            }

            reader.ReadArray(_worshippers.AsSpan());
            _convertSpell = reader.ReadInt();
            _nextConvertTurn = reader.ReadLong();
        }
    }
}
