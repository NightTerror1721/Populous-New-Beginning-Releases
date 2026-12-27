using System;
using Populous.AI.Parameters;
using Populous.AI.Tasks;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Combat;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Spells;
using Populous.Simulation.Statuses;

namespace Populous.AI.Knowledge
{
    /// <summary>
    /// The Threats module (plan F15.3, design module <c>threats</c>). Every AI turn:
    /// <list type="number">
    /// <item>marks the land within <c>watchCells</c> of own buildings and the shaman (one bit per 4×4 cells);</item>
    /// <item>gathers the known enemy people on it, and the events of the last turns (own people or buildings hit, people
    /// converted, spies unmasked, enemy spells cast there), into candidates: same tribe within <c>mergeRadius</c> = one;</item>
    /// <item>prices each one: own assets within <c>reachCells</c> (at stake), own people there (defence), the battle estimate,
    /// the kind's own loss; severity = expected loss against <c>severityRef</c> % of the worth (with the kind floors), urgency
    /// = severity discounted by the time to impact;</item>
    /// <item>merges them into <see cref="TribeAi.Threats"/>; a threat not seen again loses <c>decayPerTurn</c> severity a turn
    /// and ends at 0; it is noticed <c>reactionDelay</c> ticks after it appeared.</item>
    /// </list>
    /// Headings, routes and the passing weight come with the map analysis (F15.4); the shaman's spells are an interim
    /// <c>shamanSpellPower</c> until the spells manager prices her casts (F15.9). No allocation after construction.
    /// </summary>
    public sealed class ThreatsModule : IAiModule
    {
        /// <summary>Its factory.</summary>
        public static readonly IAiModuleFactory Factory = new ThreatsFactory();

        private const int CoarseShift = 2;
        private const int EventCapacity = 32;
        private const int InitialAssets = 256;
        private const int SubUnitsPerCell = MapMetrics.UnitsPerCell << WorldCoord.SubUnitBits;

        private readonly TribeAi _ai;
        private readonly Candidate[] _candidates = new Candidate[ThreatList.Capacity];
        private readonly Hit[] _hits = new Hit[EventCapacity];
        private readonly bool[] _matched = new bool[ThreatList.Capacity];
        private WorldCoord _shamanAt;
        private bool _hasShaman;
        private int _shamanWatch;
        private int _territoryCells;
        private int _watchRingCells;
        private Asset[] _assets = new Asset[InitialAssets];
        private int _assetCount;
        private int _candidateCount;
        private int _hitCount;

        private ThreatsModule(TribeAi ai) => _ai = ai;

        private enum HitKind : byte
        {
            UnitHit = 0,
            BuildingHit = 1,
            Converted = 2,
            Unmasked = 3,
            Cast = 4,
        }

        /// <inheritdoc />
        public AiModuleId Id => AiModuleId.Threats;

        /// <inheritdoc />
        public int PeriodTurns => 1;

        /// <inheritdoc />
        public void Observe(in SimEvent simEvent, in AiContext context)
        {
            IWorldView view = context.View;
            TribeId tribe = context.Tribe;
            SimEventKind kind = simEvent.Kind;
            if (kind == EffectEvents.UnitDamaged)
            {
                TribeId source = TribeId.FromRaw((int)simEvent.C);
                bool friendly = source == tribe || view.Relations.IsAllied(source, tribe); // its own or an ally's spell: nobody to blame
                if (TryUnit(view, simEvent.A, out UnitData unit))
                {
                    if (unit.Owner == tribe)
                    {
                        Record(HitKind.UnitHit, friendly ? TribeId.Neutral : source, unit.Transform.Position, 0, context.Tick, view.Map.Metrics);
                    }
                }
                else if (!friendly)
                {
                    // Released in the same tick (instant death): the event keeps where it was; count it on the watched land.
                    WorldCoord at = WorldCoord.FromRaw((int)(simEvent.D >> 32), unchecked((int)simEvent.D));
                    if (InArea(view, at))
                    {
                        Record(HitKind.UnitHit, source, at, 0, context.Tick, view.Map.Metrics);
                    }
                }
            }
            else if (kind == SimEventKinds.BuildingDamaged)
            {
                if (simEvent.C == tribe.Raw && EntityId.TryFromRaw(unchecked((ulong)simEvent.A), out EntityId id)
                    && view.Entities.Buildings.TryRead(id, out int slot))
                {
                    Record(HitKind.BuildingHit, TribeId.Neutral, view.Entities.Buildings.Read(slot).Transform.Position, 0, context.Tick, view.Map.Metrics);
                }
            }
            else if (kind == EffectEvents.UnitConverted)
            {
                if (simEvent.B == tribe.Raw && simEvent.C != tribe.Raw && !view.Relations.IsAllied(TribeId.FromRaw((int)simEvent.C), tribe)
                    && TryUnit(view, simEvent.A, out UnitData unit))
                {
                    Record(HitKind.Converted, TribeId.FromRaw((int)simEvent.C), unit.Transform.Position, 0, context.Tick, view.Map.Metrics);
                }
            }
            else if (kind == CombatEvents.SpyUnmasked)
            {
                if (TryUnit(view, simEvent.A, out UnitData spy) && view.Relations.AreEnemies(spy.Owner, tribe))
                {
                    Record(HitKind.Unmasked, spy.Owner, spy.Transform.Position, 0, context.Tick, view.Map.Metrics);
                }
            }
            else if (kind == Casting.Cast)
            {
                TribeId caster = TribeId.FromRaw((int)simEvent.A);
                if (caster != tribe && !caster.IsNeutral && !view.Relations.IsAllied(caster, tribe))
                {
                    Record(HitKind.Cast, caster, WorldCoord.FromRaw((int)simEvent.C, (int)simEvent.D), (int)simEvent.B, context.Tick, view.Map.Metrics);
                }
            }
        }

        /// <inheritdoc />
        public void Think(in AiContext context)
        {
            IWorldView view = context.View;
            AiShared shared = _ai.Shared;
            AiKnowledgeParameters ids = _ai.KnowledgeParameters;
            shared.Census.Refresh(view);
            if (_ai.Valuation.Tick == long.MinValue)
            {
                _ai.Valuation.Refresh(view, context.Parameters, ids);
            }

            RefreshArea(view, context);
            _candidateCount = 0;
            int merge = context.Parameters.Get(ids.MergeRadius);
            GatherEnemies(view, context, merge);
            GatherIntruders(view, context, merge);
            GatherHits(view, context, merge);
            GatherListeners(view, context, merge);
            _hitCount = 0;
            if (_candidateCount > 0)
            {
                CollectAssets(view, context.Tribe);
            }

            for (int i = 0; i < _candidateCount; i++)
            {
                Price(ref _candidates[i], view, context);
            }

            Merge(context, merge);
        }

        /// <inheritdoc />
        public void OnTaskEnded(in AiTask task, in AiContext context)
        {
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(_hitCount);
            for (int i = 0; i < _hitCount; i++)
            {
                hasher.Add((int)_hits[i].Kind);
                hasher.Add(_hits[i].Source.Raw);
                hasher.Add(_hits[i].At.RawX);
                hasher.Add(_hits[i].At.RawZ);
                hasher.Add(_hits[i].Extra);
                hasher.Add(_hits[i].Tick);
                hasher.Add(_hits[i].Count);
            }
        }

        // ── Gathering ──────────────────────────────────────────────────────────────────────────────────────────────────

        // Repeated hits of the same kind, source and 4×4-cell block add to one entry; when the ring is full a rare hit
        // (conversion, spy, cast) takes the place of a damage hit, so a busy fight cannot hide it.
        private void Record(HitKind kind, TribeId source, WorldCoord at, int extra, long tick, MapMetrics metrics)
        {
            CellCoord cell = metrics.CellOf(at);
            int block = (cell.X >> CoarseShift) + ((cell.Z >> CoarseShift) << 16);
            for (int i = 0; i < _hitCount; i++)
            {
                ref Hit hit = ref _hits[i];
                if (hit.Kind == kind && hit.Source == source && hit.Extra == extra && hit.Block == block)
                {
                    hit.Count++;
                    hit.Tick = Math.Max(hit.Tick, tick);
                    return;
                }
            }

            int index = _hitCount;
            if (index >= EventCapacity)
            {
                if (kind == HitKind.UnitHit || kind == HitKind.BuildingHit)
                {
                    return;
                }

                index = -1;
                for (int i = EventCapacity - 1; i >= 0 && index < 0; i--)
                {
                    if (_hits[i].Kind == HitKind.UnitHit || _hits[i].Kind == HitKind.BuildingHit)
                    {
                        index = i;
                    }
                }

                if (index < 0)
                {
                    return;
                }
            }
            else
            {
                _hitCount++;
            }

            _hits[index] = new Hit { Kind = kind, Source = source, At = at, Extra = extra, Tick = tick, Block = block, Count = 1 };
        }

        // The territory field round own buildings (rebuilt when they change) and the shaman's watch disc (the original defends
        // land within ~10 cells of any building). The field reaches the warning ring and the pursuit edge, whichever is
        // farther.
        private void RefreshArea(IWorldView view, in AiContext context)
        {
            AiKnowledgeParameters ids = _ai.KnowledgeParameters;
            _territoryCells = context.Parameters.Get(ids.TerritoryCells);
            _watchRingCells = _territoryCells + context.Parameters.Get(ids.WarnCells);
            int pursuit = _territoryCells + context.Parameters.Get(_ai.OperationsParameters.PursueCells);
            _ai.Territory.Refresh(view, context.Tribe, Math.Max(_watchRingCells, pursuit));
            ref readonly AiWorldCensus.TribeTotals own = ref _ai.Shared.Census.Totals(context.Tribe);
            _hasShaman = !own.Shaman.IsNone;
            _shamanAt = own.ShamanPosition;
            _shamanWatch = context.Parameters.Get(ids.WatchCells);
        }

        // Watched: the warning ring round own buildings (territory + warnCells, water too) or watchCells round the own shaman.
        private bool InArea(IWorldView view, WorldCoord at) =>
            _ai.Territory.IsWithin(view, at, _watchRingCells)
            || (_hasShaman && view.Map.Metrics.IsWithinUnits(_shamanAt, at, _shamanWatch * MapMetrics.UnitsPerCell));

        private bool OnTerritory(IWorldView view, WorldCoord at) => _ai.Territory.IsTerritory(view, at, _territoryCells);

        // Known enemy people on the watched land (as the tribe knows them: in full without fog, from memory with it).
        private void GatherEnemies(IWorldView view, in AiContext context, int merge)
        {
            TribeId tribe = context.Tribe;
            TribeKnowledge knowledge = _ai.Knowledge;
            MapMetrics metrics = view.Map.Metrics;
            if (knowledge.Omniscient)
            {
                EntityPoolView<UnitData> units = view.Entities.Units;
                for (int slot = 0; slot < units.HighWater; slot++)
                {
                    if (!units.IsAliveSlot(slot))
                    {
                        continue;
                    }

                    ref readonly UnitData unit = ref units.Read(slot);
                    if (unit.Owner == tribe || unit.Owner.IsNeutral || unit.Health <= 0
                        || unit.Statuses.Has(StatusModifierKind.HiddenFromOthers) || Disguise.IsShowing(in unit)
                        || view.Relations.IsAllied(unit.Owner, tribe) || !InArea(view, unit.Transform.Position))
                    {
                        continue;
                    }

                    AddEnemy(view, unit.Owner, unit.Definition.Value, unit.Transform.Position, merge, context.Tick);
                }

                return;
            }

            // Under fog only fresh sightings make threats (P4): an old one keeps a threat alive where nobody may be any more.
            long fresh = context.Parameters.Get(_ai.KnowledgeParameters.ThreatMemoryTicks);
            EnemyMemory memory = knowledge.Memory;
            for (int i = 0; i < memory.Count; i++)
            {
                ref readonly KnownEntity entry = ref memory.At(i);
                if (entry.Id.Kind == EntityKind.Unit && context.Tick - entry.SeenTick <= fresh && !view.Relations.IsAllied(entry.Owner, tribe)
                    && InArea(view, entry.Position))
                {
                    AddEnemy(view, entry.Owner, entry.Definition, entry.Position, merge, entry.SeenTick);
                }
            }
        }

        private void AddEnemy(IWorldView view, TribeId owner, int definition, WorldCoord at, int merge, long seen)
        {
            int index = CandidateFor(view.Map.Metrics, owner, at, merge);
            if (index < 0)
            {
                return;
            }

            ref Candidate candidate = ref _candidates[index];
            candidate.InTerritory |= OnTerritory(view, at);
            if (_ai.Shared.Content.IsShaman(definition))
            {
                candidate.Threat.WithShaman = true;
                ref readonly UnitPower shaman = ref _ai.Valuation.Power(definition);
                candidate.Threat.Attackers.Add(shaman.DpsUnits + _ai.Parameters.Get(_ai.KnowledgeParameters.ShamanSpellPower),
                    shaman.DpsBuildings, shaman.Health);
            }
            else
            {
                candidate.Threat.Attackers.Add(in _ai.Valuation.Power(definition));
                candidate.Speed += view.Definitions.Unit(DefinitionIndex.FromInt(definition)).SpeedRawPerTick;
                candidate.Walkers++;
            }

            candidate.Threat.LastTick = Math.Max(candidate.Threat.LastTick, seen);
        }

        // Enemy buildings (plans included) standing on the territory (the original's intruder scan looks at people and
        // buildings): as the tribe knows them, in full without fog, from memory with it (a building is remembered until its
        // place is seen empty).
        private void GatherIntruders(IWorldView view, in AiContext context, int merge)
        {
            if (!_ai.Territory.HasAny)
            {
                return;
            }

            TribeId tribe = context.Tribe;
            TribeKnowledge knowledge = _ai.Knowledge;
            if (knowledge.Omniscient)
            {
                EntityPoolView<BuildingData> buildings = view.Entities.Buildings;
                for (int slot = 0; slot < buildings.HighWater; slot++)
                {
                    if (!buildings.IsAliveSlot(slot))
                    {
                        continue;
                    }

                    ref readonly BuildingData building = ref buildings.Read(slot);
                    if (building.Owner != tribe && !building.Owner.IsNeutral && building.Phase != BuildingPhase.None
                        && building.Phase != BuildingPhase.Collapsing && !view.Relations.IsAllied(building.Owner, tribe))
                    {
                        AddIntruder(view, building.Owner, building.Transform.Position, merge, context.Tick);
                    }
                }

                return;
            }

            EnemyMemory memory = knowledge.Memory;
            for (int i = 0; i < memory.Count; i++)
            {
                ref readonly KnownEntity entry = ref memory.At(i);
                if (entry.Id.Kind == EntityKind.Building && !entry.Owner.IsNeutral && !view.Relations.IsAllied(entry.Owner, tribe))
                {
                    AddIntruder(view, entry.Owner, entry.Position, merge, entry.SeenTick);
                }
            }
        }

        private void AddIntruder(IWorldView view, TribeId owner, WorldCoord at, int merge, long seen)
        {
            if (!OnTerritory(view, at))
            {
                return;
            }

            int index = CandidateFor(view.Map.Metrics, owner, at, merge, intruder: true);
            if (index >= 0)
            {
                ref Candidate candidate = ref _candidates[index];
                candidate.InTerritory = true;
                candidate.Intruders++;
                candidate.Threat.LastTick = Math.Max(candidate.Threat.LastTick, seen);
            }
        }

        // Own people listening to an enemy preacher count as conversions on its threat (a preacher in the base preached with
        // nobody stopping it: before, only finished conversions made it a threat).
        private void GatherListeners(IWorldView view, in AiContext context, int merge)
        {
            EntityPoolView<UnitData> units = view.Entities.Units;
            MapMetrics metrics = view.Map.Metrics;
            for (int slot = 0; slot < units.HighWater; slot++)
            {
                if (!units.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly UnitData listener = ref units.Read(slot);
                if (listener.Owner != context.Tribe || listener.Activity.Kind != Populous.Simulation.Behaviours.ActivityKinds.Listen
                    || !units.TryRead(listener.Activity.Target, out int preacherSlot))
                {
                    continue;
                }

                ref readonly UnitData preacher = ref units.Read(preacherSlot);
                if (preacher.Owner == context.Tribe || preacher.Owner.IsNeutral || view.Relations.IsAllied(preacher.Owner, context.Tribe))
                {
                    continue;
                }

                int index = CandidateFor(metrics, preacher.Owner, preacher.Transform.Position, merge);
                if (index >= 0)
                {
                    ref Candidate candidate = ref _candidates[index];
                    candidate.InTerritory |= OnTerritory(view, preacher.Transform.Position) || OnTerritory(view, listener.Transform.Position);
                    candidate.Conversions++;
                    candidate.Threat.LastTick = Math.Max(candidate.Threat.LastTick, context.Tick);
                }
            }
        }

        private void GatherHits(IWorldView view, in AiContext context, int merge)
        {
            MapMetrics metrics = view.Map.Metrics;
            AiContentIndex content = _ai.Shared.Content;
            for (int i = 0; i < _hitCount; i++)
            {
                ref readonly Hit hit = ref _hits[i];
                if (hit.Kind == HitKind.Cast && !InArea(view, hit.At))
                {
                    continue;
                }

                int index = CandidateFor(metrics, hit.Source, hit.At, merge);
                if (index < 0)
                {
                    continue;
                }

                ref Candidate candidate = ref _candidates[index];
                candidate.Threat.LastTick = Math.Max(candidate.Threat.LastTick, hit.Tick);
                candidate.InTerritory |= OnTerritory(view, hit.At);
                switch (hit.Kind)
                {
                    case HitKind.UnitHit:
                        candidate.UnitHits += hit.Count;
                        break;
                    case HitKind.BuildingHit:
                        candidate.BuildingHits += hit.Count;
                        break;
                    case HitKind.Converted:
                        candidate.Conversions += hit.Count;
                        break;
                    case HitKind.Unmasked:
                        candidate.Spies += hit.Count;
                        break;
                    default:
                        AiTraits spell = hit.Extra >= 0 && hit.Extra < content.SpellCount ? content.Spell(hit.Extra) : AiTraits.None;
                        if (spell.SpellRole == AiSpellRole.Route)
                        {
                            candidate.Bridges += hit.Count;
                        }
                        else if ((spell.Roles & AiRoles.Terrain) != 0)
                        {
                            candidate.TerrainCasts += hit.Count;
                            candidate.DangerCells = Math.Max(candidate.DangerCells, spell.Danger.RadiusCells);
                        }
                        else
                        {
                            candidate.UnitHits += hit.Count;
                        }

                        break;
                }
            }
        }

        // The candidate of `source` within `merge` cells of `at`, or a new one (−1 when full). Intruding buildings keep
        // candidates of their own (every point an intruder), so a group outside the territory is not pulled onto it.
        private int CandidateFor(MapMetrics metrics, TribeId source, WorldCoord at, int merge, bool intruder = false)
        {
            long limit = (long)merge * SubUnitsPerCell;
            limit *= limit;
            for (int i = 0; i < _candidateCount; i++)
            {
                ref Candidate candidate = ref _candidates[i];
                if (candidate.Threat.Source == source && candidate.IntrudersOnly == intruder && Squared(metrics.Offset(candidate.Centre(metrics), at)) <= limit)
                {
                    candidate.Include(metrics, at);
                    return i;
                }
            }

            if (_candidateCount == _candidates.Length)
            {
                return -1;
            }

            _candidates[_candidateCount] = default;
            _candidates[_candidateCount].Threat.Source = source;
            _candidates[_candidateCount].Anchor = at;
            _candidates[_candidateCount].Include(metrics, at);
            return _candidateCount++;
        }

        // ── Pricing ────────────────────────────────────────────────────────────────────────────────────────────────────

        // One pass over the tribe's own people and buildings (not plans), valued once, for every candidate to price against.
        private void CollectAssets(IWorldView view, TribeId tribe)
        {
            Valuation valuation = _ai.Valuation;
            AiContentIndex content = _ai.Shared.Content;
            _assetCount = 0;
            EntityPoolView<UnitData> units = view.Entities.Units;
            for (int slot = 0; slot < units.HighWater; slot++)
            {
                if (!units.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly UnitData unit = ref units.Read(slot);
                int definition = unit.Definition.Value;
                if (unit.Owner != tribe || unit.Health <= 0 || definition >= content.UnitCount)
                {
                    continue;
                }

                ref Asset asset = ref NextAsset();
                asset = new Asset { At = unit.Transform.Position, Value = valuation.ValueOf(view, in unit), Definition = definition,
                    IsShaman = content.IsShaman(definition) };
            }

            AiWorldCensus census = _ai.Shared.Census;
            EntityPoolView<BuildingData> buildings = view.Entities.Buildings;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (!buildings.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly BuildingData building = ref buildings.Read(slot);
                if (building.Owner != tribe || building.Phase == BuildingPhase.None || building.Phase == BuildingPhase.Plan)
                {
                    continue;
                }

                int definition = building.Definition.Value;
                int finished = census.BuildingsDone(tribe, definition);
                bool gives = content.TrainsUnit(definition) >= 0 || content.MakesVehicle(definition) >= 0;
                ref Asset asset = ref NextAsset();
                asset = new Asset { At = building.Transform.Position, Value = valuation.ValueOf(view, in building, finished), Definition = definition,
                    IsBuilding = true, LastTrainer = gives && finished <= 1 && building.Phase == BuildingPhase.Active };
            }
        }

        // The next free asset slot (the buffer doubles when full: rare, only as the tribe grows).
        private ref Asset NextAsset()
        {
            if (_assetCount == _assets.Length)
            {
                Array.Resize(ref _assets, _assets.Length * 2);
            }

            return ref _assets[_assetCount++];
        }

        private void Price(ref Candidate candidate, IWorldView view, in AiContext context)
        {
            AiKnowledgeParameters ids = _ai.KnowledgeParameters;
            Valuation valuation = _ai.Valuation;
            MapMetrics metrics = view.Map.Metrics;
            TribeId tribe = context.Tribe;
            ref Threat threat = ref candidate.Threat;
            threat.Centre = candidate.Centre(metrics);
            long reachCells = Math.Max(context.Parameters.Get(ids.ReachCells), candidate.DangerCells);
            long reach = reachCells * SubUnitsPerCell;
            long reachSquared = reach * reach;
            long nearest = long.MaxValue;
            bool shamanInReach = false;
            bool lastTrainerInReach = false;
            long bestBuilding = 0;
            long buildingsAtStake = 0;

            for (int i = 0; i < _assetCount; i++)
            {
                ref readonly Asset asset = ref _assets[i];
                long squared = Squared(metrics.Offset(threat.Centre, asset.At));
                if (squared > reachSquared)
                {
                    continue;
                }

                nearest = Math.Min(nearest, squared);
                threat.AtStake += asset.Value;
                if (asset.IsBuilding)
                {
                    buildingsAtStake += asset.Value;
                    candidate.HasBuildings = true;
                    bestBuilding = Math.Max(bestBuilding, asset.Value);
                    lastTrainerInReach |= asset.LastTrainer;
                }
                else
                {
                    threat.Defenders.Add(in valuation.Power(asset.Definition));
                    shamanInReach |= asset.IsShaman;
                }
            }

            long attackers = threat.Attackers.Strength;
            int noise = context.Parameters.Get(ids.ValuationNoise);
            if (noise > 0 && attackers > 0)
            {
                int error = context.Rng.NextRange(-noise, noise + 1);
                attackers = attackers * (100 + error) / 100;
            }

            bool unseen = threat.Attackers.Count == 0;
            threat.WinPercent = unseen ? 100 : Valuation.WinPercent(attackers, threat.Defenders.Strength, context.Parameters.Get(ids.BattleSharpness));
            long loss = unseen ? 0 : threat.AtStake * threat.WinPercent / 100;
            int brave = context.Parameters.Get(ids.ValueBrave);
            loss += (long)candidate.Conversions * 2 * brave;
            if (candidate.Spies > 0)
            {
                loss += bestBuilding;
            }

            if (candidate.TerrainCasts > 0 || candidate.Bridges > 0)
            {
                loss += buildingsAtStake;
            }

            if (unseen && (candidate.UnitHits > 0 || candidate.BuildingHits > 0))
            {
                loss += Math.Max(bestBuilding, brave);
            }

            threat.InTerritory = candidate.InTerritory;
            threat.Intruders = candidate.Intruders;
            threat.Warned = _ai.Territory.IsWithin(view, threat.Centre, _watchRingCells);
            threat.Kind = KindOf(in candidate, shamanInReach);
            if (threat.Kind == ThreatKind.ShamanInDanger)
            {
                EntityPoolView<UnitData> units = view.Entities.Units;
                EntityId shaman = _ai.Shared.Census.Totals(tribe).Shaman;
                if (units.TryRead(shaman, out int shamanSlot))
                {
                    loss += valuation.ValueOf(view, in units.Read(shamanSlot));
                }
            }

            threat.ExpectedLoss = loss;
            long reference = Math.Max(1, valuation.Worth * context.Parameters.Get(ids.SeverityRef) / 100);
            int severity = (int)Math.Min(100, loss * 100 / reference);
            severity = Floors(severity, in threat, view, tribe, shamanInReach, lastTrainerInReach, reachSquared, metrics);
            if (threat.Intruders > 0)
            {
                severity = Math.Max(severity, context.Parameters.Get(ids.IntrusionSeverity));
            }

            threat.Severity = severity;
            threat.TimeToImpactSeconds = TimeToImpact(in candidate, view, nearest);
            int falloff = context.Parameters.Get(ids.UrgencyFalloff);
            threat.Urgency = (int)((long)severity * 100 / (100 + ((long)threat.TimeToImpactSeconds * falloff)));
        }

        private static ThreatKind KindOf(in Candidate candidate, bool shamanInReach)
        {
            ref readonly Threat threat = ref candidate.Threat;
            if (candidate.Conversions > 0)
            {
                return ThreatKind.PreacherConverting;
            }

            if (candidate.Spies > 0)
            {
                return ThreatKind.SpyInBase;
            }

            if (candidate.Bridges > 0)
            {
                return ThreatKind.BridgeLanding;
            }

            if (candidate.TerrainCasts > 0)
            {
                return ThreatKind.TerrainAttack;
            }

            if (threat.Attackers.Count == 0)
            {
                // Hits with nobody seen but an enemy building on the land (a tower shooting): the building is what to wreck.
                return candidate.Intruders > 0 ? ThreatKind.Intrusion : candidate.BuildingHits > 0 ? ThreatKind.Siege : ThreatKind.SpellHazard;
            }

            if (shamanInReach && threat.WinPercent >= 50)
            {
                return ThreatKind.ShamanInDanger;
            }

            if (candidate.Walkers == 0 && threat.WithShaman)
            {
                return ThreatKind.EnemyShamanNear;
            }

            if (candidate.BuildingHits > 0)
            {
                return ThreatKind.Siege;
            }

            if (candidate.HasBuildings)
            {
                return ThreatKind.BaseAttack;
            }

            return ThreatKind.Raid;
        }

        // Design floors: the shaman with no reincarnation site 90, the site itself 70, the last needed trainer 60.
        private static int Floors(int severity, in Threat threat, IWorldView view, TribeId tribe, bool shamanInReach, bool lastTrainer,
            long reachSquared, MapMetrics metrics)
        {
            bool winning = threat.WinPercent >= 50 && threat.Attackers.Count > 0;
            bool hasSite = view.Sites.IsEnabled(tribe) && view.Sites.TryGetCentre(tribe, out WorldCoord site);
            if (threat.Kind == ThreatKind.ShamanInDanger && !hasSite)
            {
                severity = Math.Max(severity, 90);
            }

            if (winning && view.Sites.TryGetCentre(tribe, out site) && Squared(metrics.Offset(threat.Centre, site)) <= reachSquared)
            {
                severity = Math.Max(severity, 70);
            }

            if (winning && lastTrainer)
            {
                severity = Math.Max(severity, 60);
            }

            return severity;
        }

        private static int TimeToImpact(in Candidate candidate, IWorldView view, long nearestSquared)
        {
            if (nearestSquared == long.MaxValue || candidate.Walkers == 0)
            {
                return 0;
            }

            long speed = Math.Max(1, candidate.Speed / candidate.Walkers);
            long perSecond = speed * view.Rate.TicksPerSecond;
            return (int)Math.Min(int.MaxValue, Sqrt(nearestSquared) / perSecond);
        }

        // ── Merging ────────────────────────────────────────────────────────────────────────────────────────────────────

        private void Merge(in AiContext context, int merge)
        {
            ThreatList list = _ai.Threats;
            MapMetrics metrics = context.View.Map.Metrics;
            long limit = (long)merge * SubUnitsPerCell;
            limit *= limit;
            int delay = context.Parameters.Get(_ai.KnowledgeParameters.ReactionDelay);
            Array.Clear(_matched, 0, _matched.Length);
            for (int c = 0; c < _candidateCount; c++)
            {
                ref Threat fresh = ref _candidates[c].Threat;
                int found = -1;
                for (int t = 0; t < list.Count && found < 0; t++)
                {
                    ref readonly Threat old = ref list.At(t);
                    if (!_matched[t] && old.Source == fresh.Source && Squared(metrics.Offset(old.Centre, fresh.Centre)) <= limit)
                    {
                        found = t;
                    }
                }

                if (found >= 0)
                {
                    fresh.FirstTick = list.At(found).FirstTick;
                    list.Edit(found) = fresh;
                    _matched[found] = true;
                }
                else
                {
                    fresh.FirstTick = context.Tick;
                    if (list.TryAdd(in fresh))
                    {
                        _matched[list.Count - 1] = true;
                    }
                    else
                    {
                        // Full: a worse threat takes the place of the mildest one not seen again this turn.
                        int weakest = -1;
                        for (int t = 0; t < list.Count; t++)
                        {
                            if (!_matched[t] && (weakest < 0 || list.At(t).Severity < list.At(weakest).Severity))
                            {
                                weakest = t;
                            }
                        }

                        if (weakest >= 0 && list.At(weakest).Severity < fresh.Severity)
                        {
                            list.Edit(weakest) = fresh;
                            _matched[weakest] = true;
                        }
                    }
                }
            }

            int decay = context.Parameters.Get(_ai.KnowledgeParameters.DecayPerTurn);
            for (int t = list.Count - 1; t >= 0; t--)
            {
                ref Threat threat = ref list.Edit(t);
                if (!_matched[t])
                {
                    threat.Severity -= decay;
                    threat.Urgency = Math.Min(threat.Urgency, Math.Max(0, threat.Severity));
                    if (threat.Severity <= 0)
                    {
                        list.RemoveAt(t);
                        _matched[t] = _matched[list.Count];
                        continue;
                    }
                }

                threat.Noticed = context.Tick - threat.FirstTick >= delay;
            }
        }

        private static long Squared(WorldOffset offset) => ((long)offset.RawX * offset.RawX) + ((long)offset.RawZ * offset.RawZ);

        private static long Sqrt(long value) => value <= 0 ? 0 : IntMath.Sqrt((ulong)value);

        private static bool TryUnit(IWorldView view, long raw, out UnitData unit)
        {
            if (EntityId.TryFromRaw(unchecked((ulong)raw), out EntityId id) && view.Entities.Units.TryRead(id, out int slot))
            {
                unit = view.Entities.Units.Read(slot);
                return true;
            }

            unit = default;
            return false;
        }

        private struct Hit
        {
            public HitKind Kind;
            public TribeId Source;
            public WorldCoord At;
            public int Extra;
            public long Tick;
            public int Block;
            public int Count;

            /// <summary>Writes every field, in declaration order (plan F17.3; add new fields here and in <see cref="ReadState"/>).</summary>
            internal readonly void WriteState(StateWriter writer)
            {
                writer.Add((byte)Kind);
                writer.Add(Source);
                writer.Add(At);
                writer.Add(Extra);
                writer.Add(Tick);
                writer.Add(Block);
                writer.Add(Count);
            }

            /// <summary>Reads what <see cref="WriteState"/> wrote.</summary>
            internal void ReadState(StateReader reader)
            {
                Kind = (Populous.AI.Knowledge.ThreatsModule.HitKind)reader.ReadByte();
                Source = reader.ReadTribeId();
                At = reader.ReadWorldCoord();
                Extra = reader.ReadInt();
                Tick = reader.ReadLong();
                Block = reader.ReadInt();
                Count = reader.ReadInt();
            }
        }

        private struct Asset
        {
            public WorldCoord At;
            public long Value;
            public int Definition;
            public bool IsShaman;
            public bool IsBuilding;
            public bool LastTrainer;

            /// <summary>Writes every field, in declaration order (plan F17.3; add new fields here and in <see cref="ReadState"/>).</summary>
            internal readonly void WriteState(StateWriter writer)
            {
                writer.Add(At);
                writer.Add(Value);
                writer.Add(Definition);
                writer.Add(IsShaman);
                writer.Add(IsBuilding);
                writer.Add(LastTrainer);
            }

            /// <summary>Reads what <see cref="WriteState"/> wrote.</summary>
            internal void ReadState(StateReader reader)
            {
                At = reader.ReadWorldCoord();
                Value = reader.ReadLong();
                Definition = reader.ReadInt();
                IsShaman = reader.ReadBool();
                IsBuilding = reader.ReadBool();
                LastTrainer = reader.ReadBool();
            }
        }

        private struct Candidate
        {
            public Threat Threat;
            public WorldCoord Anchor;
            public long SumX;
            public long SumZ;
            public int Points;
            public long Speed;
            public int Walkers;
            public int UnitHits;
            public int BuildingHits;
            public int Conversions;
            public int Spies;
            public int Bridges;
            public int TerrainCasts;
            public int DangerCells;
            public bool HasBuildings;
            public bool InTerritory;
            public int Intruders;

            /// <summary>Every point is an intruding building (derived, not saved).</summary>
            public readonly bool IntrudersOnly => Points > 0 && Intruders == Points;

            public void Include(MapMetrics metrics, WorldCoord at)
            {
                WorldOffset offset = metrics.Offset(Anchor, at);
                SumX += offset.RawX;
                SumZ += offset.RawZ;
                Points++;
            }

            public readonly WorldCoord Centre(MapMetrics metrics) =>
                Points == 0 ? Anchor : metrics.Wrap(Anchor + WorldOffset.FromRaw((int)(SumX / Points), (int)(SumZ / Points)));

            /// <summary>Writes every field, in declaration order (plan F17.3; add new fields here and in <see cref="ReadState"/>).</summary>
            internal readonly void WriteState(StateWriter writer)
            {
                Threat.WriteState(writer);
                writer.Add(Anchor);
                writer.Add(SumX);
                writer.Add(SumZ);
                writer.Add(Points);
                writer.Add(Speed);
                writer.Add(Walkers);
                writer.Add(UnitHits);
                writer.Add(BuildingHits);
                writer.Add(Conversions);
                writer.Add(Spies);
                writer.Add(Bridges);
                writer.Add(TerrainCasts);
                writer.Add(DangerCells);
                writer.Add(HasBuildings);
                writer.Add(InTerritory);
                writer.Add(Intruders);
            }

            /// <summary>Reads what <see cref="WriteState"/> wrote.</summary>
            internal void ReadState(StateReader reader, ushort version)
            {
                Threat.ReadState(reader, version);
                Anchor = reader.ReadWorldCoord();
                SumX = reader.ReadLong();
                SumZ = reader.ReadLong();
                Points = reader.ReadInt();
                Speed = reader.ReadLong();
                Walkers = reader.ReadInt();
                UnitHits = reader.ReadInt();
                BuildingHits = reader.ReadInt();
                Conversions = reader.ReadInt();
                Spies = reader.ReadInt();
                Bridges = reader.ReadInt();
                TerrainCasts = reader.ReadInt();
                DangerCells = reader.ReadInt();
                HasBuildings = reader.ReadBool();
                InTerritory = version >= 4 && reader.ReadBool();
                Intruders = version >= 4 ? reader.ReadInt() : 0;
            }
        }

        private sealed class ThreatsFactory : IAiModuleFactory
        {
            public IAiModule Create(TribeAi ai) => new ThreatsModule(ai);
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        public void WriteState(StateWriter writer)
        {
            writer.Add(_candidates.Length);
            for (int i = 0; i < _candidates.Length; i++)
            {
                _candidates[i].WriteState(writer);
            }

            writer.Add(_hits.Length);
            for (int i = 0; i < _hits.Length; i++)
            {
                _hits[i].WriteState(writer);
            }

            writer.AddArray(_matched);
            writer.Add(_shamanAt);
            writer.Add(_hasShaman);
            writer.Add(_shamanWatch);
            writer.Add(_territoryCells);
            writer.Add(_watchRingCells);
            writer.Add(_assets.Length);
            for (int i = 0; i < _assets.Length; i++)
            {
                _assets[i].WriteState(writer);
            }

            writer.Add(_assetCount);
            writer.Add(_candidateCount);
            writer.Add(_hitCount);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        public void ReadState(StateReader reader)
        {
            reader.ExpectCount(_candidates.Length);
            for (int i = 0; i < _candidates.Length; i++)
            {
                _candidates[i].ReadState(reader, _ai.ReadingVersion);
            }

            reader.ExpectCount(_hits.Length);
            for (int i = 0; i < _hits.Length; i++)
            {
                _hits[i].ReadState(reader);
            }

            reader.ReadArray(_matched.AsSpan());
            if (_ai.ReadingVersion >= 4)
            {
                _shamanAt = reader.ReadWorldCoord();
                _hasShaman = reader.ReadBool();
                _shamanWatch = reader.ReadInt();
                _territoryCells = reader.ReadInt();
                _watchRingCells = reader.ReadInt();
            }
            else
            {
                ulong[] area = Array.Empty<ulong>(); // the old 4×4-cell watch bits: rebuilt as the territory at the next turn
                reader.ReadArray(ref area, 1 << 24);
                _hasShaman = false;
                _territoryCells = 0;
                _watchRingCells = 0;
                _shamanWatch = 0;
            }
            int assetsCount = reader.ReadCount(1 << 24);
            if (_assets.Length != assetsCount)
            {
                _assets = new Asset[assetsCount];
            }

            for (int i = 0; i < _assets.Length; i++)
            {
                _assets[i].ReadState(reader);
            }

            _assetCount = reader.ReadInt();
            _candidateCount = reader.ReadInt();
            _hitCount = reader.ReadInt();
        }
    }
}
