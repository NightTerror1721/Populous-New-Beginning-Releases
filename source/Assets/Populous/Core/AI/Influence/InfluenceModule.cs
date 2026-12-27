using System;
using Populous.AI.Knowledge;
using Populous.AI.MapAnalysis;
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

namespace Populous.AI.Influence
{
    /// <summary>
    /// The Influence module (plan F15.4, design module <c>influence</c>): every <c>influenceTurns</c> AI turns rebuilds the
    /// tribe's <see cref="InfluenceMap"/> from what it knows: own people (strength = √(dps × health), additive like the square
    /// law) and buildings (value), known enemies (the world without fog, the memory with it; allies are neither), trees
    /// (wood value) and the danger zones of recent dangerous spells (seen as Cast events). The tribes refresh on their own
    /// turns, so the work is spread over the ticks.
    /// </summary>
    public sealed class InfluenceModule : IAiModule
    {
        /// <summary>Its factory.</summary>
        public static readonly IAiModuleFactory Factory = new InfluenceFactory();

        private const int MaxZones = 16;
        private const int DangerAmount = 1000;

        private readonly TribeAi _ai;
        private readonly Zone[] _zones = new Zone[MaxZones];
        private int _zoneCount;
        private long _lastTurn = long.MinValue;

        private InfluenceModule(TribeAi ai) => _ai = ai;

        /// <inheritdoc />
        public AiModuleId Id => AiModuleId.Influence;

        /// <inheritdoc />
        public int PeriodTurns => 1;

        /// <inheritdoc />
        public void Observe(in SimEvent simEvent, in AiContext context)
        {
            if (simEvent.Kind != Casting.Cast)
            {
                return;
            }

            int spell = (int)simEvent.B;
            AiContentIndex content = _ai.Shared.Content;
            if (spell < 0 || spell >= content.SpellCount)
            {
                return;
            }

            AiDangerZone danger = content.Spell(spell).Danger;
            TribeId caster = TribeId.FromRaw((int)simEvent.A);
            bool own = caster == context.Tribe || context.View.Relations.IsAllied(caster, context.Tribe);
            if (danger.RadiusCells <= 0 || (own && !danger.HitsOwnUnits && !danger.HitsOwnBuildings))
            {
                return;
            }

            IWorldView view = context.View;
            int unitsPerSecond = Math.Max(1, view.Definitions.Source.TimeBase.UnitsPerSecond);
            long ticks = (long)Math.Max(1, danger.Turns) * view.Rate.TicksPerSecond / unitsPerSecond;
            var zone = new Zone
            {
                At = WorldCoord.FromRaw((int)simEvent.C, (int)simEvent.D),
                RadiusCells = danger.RadiusCells,
                Until = context.Tick + ticks,
            };

            if (_zoneCount < MaxZones)
            {
                _zones[_zoneCount++] = zone;
                return;
            }

            // Full: the zone that ends first makes room.
            int soonest = 0;
            for (int i = 1; i < _zoneCount; i++)
            {
                if (_zones[i].Until < _zones[soonest].Until)
                {
                    soonest = i;
                }
            }

            _zones[soonest] = zone;
        }

        /// <inheritdoc />
        public void Think(in AiContext context)
        {
            AiMapParameters ids = _ai.MapParameters;
            int every = context.Parameters.Get(ids.InfluenceTurns);
            if (_lastTurn != long.MinValue && context.Turn - _lastTurn < every)
            {
                return;
            }

            _lastTurn = context.Turn;
            IWorldView view = context.View;
            if (_ai.Valuation.Tick == long.MinValue)
            {
                _ai.Valuation.Refresh(view, context.Parameters, _ai.KnowledgeParameters);
            }

            InfluenceMap map = _ai.Influence;
            map.Begin(context.Parameters.Get(ids.FalloffCells));
            AddPeople(view, context.Tribe, map);
            AddBuildings(view, context.Tribe, map);
            AddTrees(view, map, context.Parameters.Get(_ai.KnowledgeParameters.ValueWood));
            AddZones(view, context.Tick, map);
            map.Spread();
            map.Tick = context.Tick;
        }

        /// <inheritdoc />
        public void OnTaskEnded(in AiTask task, in AiContext context)
        {
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(_lastTurn);
            hasher.Add(_zoneCount);
            for (int i = 0; i < _zoneCount; i++)
            {
                hasher.Add(_zones[i].At.RawX);
                hasher.Add(_zones[i].At.RawZ);
                hasher.Add(_zones[i].RadiusCells);
                hasher.Add(_zones[i].Until);
            }
        }

        private void AddPeople(IWorldView view, TribeId tribe, InfluenceMap map)
        {
            MapFacts facts = _ai.Shared.Map;
            Valuation valuation = _ai.Valuation;
            AiContentIndex content = _ai.Shared.Content;
            bool omniscient = _ai.Knowledge.Omniscient;
            EntityPoolView<UnitData> units = view.Entities.Units;
            for (int slot = 0; slot < units.HighWater; slot++)
            {
                if (!units.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly UnitData unit = ref units.Read(slot);
                int definition = unit.Definition.Value;
                if (unit.Health <= 0 || unit.Owner.IsNeutral || definition >= content.UnitCount)
                {
                    continue;
                }

                if (unit.Owner == tribe)
                {
                    map.Add(InfluenceLayer.Own, facts.CoarseIndex(unit.Transform.Position), Strength(valuation, definition), 0);
                }
                else if (omniscient && !view.Relations.IsAllied(unit.Owner, tribe)
                    && !unit.Statuses.Has(StatusModifierKind.HiddenFromOthers) && !Disguise.IsShowing(in unit))
                {
                    AddEnemyUnit(map, facts, valuation, definition, unit.Transform.Position);
                }
            }

            if (omniscient)
            {
                return;
            }

            EnemyMemory memory = _ai.Knowledge.Memory;
            for (int i = 0; i < memory.Count; i++)
            {
                ref readonly KnownEntity entry = ref memory.At(i);
                if (entry.Id.Kind == EntityKind.Unit && entry.Definition < content.UnitCount && !view.Relations.IsAllied(entry.Owner, tribe))
                {
                    AddEnemyUnit(map, facts, valuation, entry.Definition, entry.Position);
                }
            }
        }

        private static void AddEnemyUnit(InfluenceMap map, MapFacts facts, Valuation valuation, int definition, WorldCoord at)
        {
            int cell = facts.CoarseIndex(at);
            int strength = Strength(valuation, definition);
            map.Add(InfluenceLayer.Enemy, cell, strength, 0);
            map.Add(InfluenceLayer.Threat, cell, strength, valuation.Power(definition).RangeCells);
        }

        private void AddBuildings(IWorldView view, TribeId tribe, InfluenceMap map)
        {
            MapFacts facts = _ai.Shared.Map;
            Valuation valuation = _ai.Valuation;
            AiWorldCensus census = _ai.Shared.Census;
            bool omniscient = _ai.Knowledge.Omniscient;
            EntityPoolView<BuildingData> buildings = view.Entities.Buildings;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (!buildings.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly BuildingData building = ref buildings.Read(slot);
                if (building.Owner.IsNeutral || building.Phase == BuildingPhase.None || building.Phase == BuildingPhase.Plan)
                {
                    continue;
                }

                int cell = facts.CoarseIndex(building.Transform.Position);
                if (building.Owner == tribe)
                {
                    int value = valuation.ValueOf(view, in building, census.BuildingsDone(tribe, building.Definition.Value));
                    map.Add(InfluenceLayer.Value, cell, value, 0);
                }
                else if (omniscient && !view.Relations.IsAllied(building.Owner, tribe))
                {
                    map.Add(InfluenceLayer.EnemyValue, cell, valuation.BuildingValue(building.Definition.Value), 0);
                }
            }

            if (omniscient)
            {
                return;
            }

            EnemyMemory memory = _ai.Knowledge.Memory;
            for (int i = 0; i < memory.Count; i++)
            {
                ref readonly KnownEntity entry = ref memory.At(i);
                if (entry.Id.Kind == EntityKind.Building && !view.Relations.IsAllied(entry.Owner, tribe))
                {
                    map.Add(InfluenceLayer.EnemyValue, facts.CoarseIndex(entry.Position), valuation.BuildingValue(entry.Definition), 0);
                }
            }
        }

        private void AddTrees(IWorldView view, InfluenceMap map, int valueWood)
        {
            MapFacts facts = _ai.Shared.Map;
            if (facts.Version == 0)
            {
                return;
            }

            map.SetTrees(facts.Version, facts.Wood, valueWood);
        }

        private void AddZones(IWorldView view, long tick, InfluenceMap map)
        {
            MapFacts facts = _ai.Shared.Map;
            for (int i = _zoneCount - 1; i >= 0; i--)
            {
                if (_zones[i].Until <= tick)
                {
                    _zones[i] = _zones[--_zoneCount];
                    continue;
                }

                map.Add(InfluenceLayer.Danger, facts.CoarseIndex(_zones[i].At), DangerAmount, _zones[i].RadiusCells);
            }
        }

        // Additive fighting strength: √(dps × health), so a group's (Σ)² is its square-law strength.
        private static int Strength(Valuation valuation, int definition)
        {
            ref readonly UnitPower power = ref valuation.Power(definition);
            long product = ((long)power.DpsUnits + power.DpsBuildings) * Math.Max(0, power.Health);
            return (int)IntMath.Sqrt((ulong)Math.Max(0, product));
        }

        private struct Zone
        {
            public WorldCoord At;
            public int RadiusCells;
            public long Until;

            /// <summary>Writes every field, in declaration order (plan F17.3; add new fields here and in <see cref="ReadState"/>).</summary>
            internal readonly void WriteState(StateWriter writer)
            {
                writer.Add(At);
                writer.Add(RadiusCells);
                writer.Add(Until);
            }

            /// <summary>Reads what <see cref="WriteState"/> wrote.</summary>
            internal void ReadState(StateReader reader)
            {
                At = reader.ReadWorldCoord();
                RadiusCells = reader.ReadInt();
                Until = reader.ReadLong();
            }
        }

        private sealed class InfluenceFactory : IAiModuleFactory
        {
            public IAiModule Create(TribeAi ai) => new InfluenceModule(ai);
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        public void WriteState(StateWriter writer)
        {
            writer.Add(_zones.Length);
            for (int i = 0; i < _zones.Length; i++)
            {
                _zones[i].WriteState(writer);
            }

            writer.Add(_zoneCount);
            writer.Add(_lastTurn);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        public void ReadState(StateReader reader)
        {
            reader.ExpectCount(_zones.Length);
            for (int i = 0; i < _zones.Length; i++)
            {
                _zones[i].ReadState(reader);
            }

            _zoneCount = reader.ReadInt();
            _lastTurn = reader.ReadLong();
        }
    }
}
