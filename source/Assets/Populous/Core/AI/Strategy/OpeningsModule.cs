using System;
using Populous.AI.MapAnalysis;
using Populous.AI.Operations;
using Populous.AI.Parameters;
using Populous.AI.Tasks;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Data.AI;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;

namespace Populous.AI.Strategy
{
    /// <summary>
    /// Openings (plan F15.6b, design module <c>openings</c>): on its first turn with a base it picks a template of
    /// <see cref="AiSetup.Openings"/> whose tags all hold (the most specific; with <c>openingPlanning</c> chance, else the
    /// generic one) and runs its steps: a step's settings go into the character layer of the parameters (the earlier values
    /// kept; a change another layer owner makes to the same parameter while a step runs is undone at the step's end: a
    /// dedicated layer is for the strategist, F15.9) until its milestones are met, then the next step. It hands over (every setting back) after the last step,
    /// after <c>openingMaxTicks</c>, or when a base attack threat appears.
    /// </summary>
    public sealed class OpeningsModule : IAiModule
    {
        /// <summary>Its factory.</summary>
        public static readonly IAiModuleFactory Factory = new OpeningsFactory();

        /// <summary>Most settings one step may hold.</summary>
        public const int MaxSettings = AiOpeningCatalogSerializer.MaxSettings;

        private readonly TribeAi _ai;
        private readonly int[] _index = new int[MaxSettings];
        private readonly int[] _saved = new int[MaxSettings];
        private readonly bool[] _wasSet = new bool[MaxSettings];
        private int _held;
        private int _opening = -2;
        private int _step = -1;
        private long _startTick;

        private OpeningsModule(TribeAi ai) => _ai = ai;

        /// <inheritdoc />
        public AiModuleId Id => AiModuleId.Openings;

        /// <inheritdoc />
        public int PeriodTurns => 8;

        /// <summary>The running template's index, -1 when none (handed over or no template fits), -2 before the first pick.</summary>
        public int Opening => _opening;

        /// <summary>The running step, -1 when none.</summary>
        public int Step => _step;

        /// <inheritdoc />
        public void Observe(in SimEvent simEvent, in AiContext context)
        {
        }

        /// <inheritdoc />
        public void Think(in AiContext context)
        {
            // Pick only once the facts are there: the map analysis published and the first wood forecast made.
            if (_opening == -1 || !_ai.Base.HasCentre || context.Map.Version == 0 || context.TribeMap.MapVersion == 0
                || _ai.Wood.ForecastTurn == long.MinValue)
            {
                return;
            }

            AiOpeningCatalog openings = _ai.Openings;
            if (_opening == -2)
            {
                _opening = Pick(context, openings);
                _startTick = context.Tick;
                if (_opening < 0 || openings[_opening].Steps.Count == 0)
                {
                    _opening = -1;
                    return;
                }

                Enter(context, openings[_opening], 0);
            }

            AiOpening running = openings[_opening];
            AiOperationsParameters ids = _ai.OperationsParameters;
            if (context.Tick - _startTick >= context.Parameters.Get(ids.OpeningMaxTicks) || BaseAttacked())
            {
                HandOver(context);
                return;
            }

            while (_step < running.Steps.Count && Met(context, running.Steps[_step]))
            {
                if (_step + 1 >= running.Steps.Count)
                {
                    HandOver(context);
                    return;
                }

                Enter(context, running, _step + 1);
            }
        }

        /// <inheritdoc />
        public void OnTaskEnded(in AiTask task, in AiContext context)
        {
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(_opening);
            hasher.Add(_step);
            hasher.Add(_startTick);
            hasher.Add(_held);
        }

        // openingStyle k > 0: the style-k template that fits (most tags), else as 0. Style 0: among the templates without a
        // style, the one whose tags all hold with the most tags (first in file order on a tie); with 100 - openingPlanning
        // chance the generic one (no tags) instead. -1 when none fits.
        private int Pick(in AiContext context, AiOpeningCatalog openings)
        {
            AiOpeningTags facts = Facts(context);
            int style = context.Parameters.Get(_ai.OperationsParameters.OpeningStyle);
            if (style > 0 && style <= openings.StyleCount)
            {
                int styled = Best(openings, facts, style, out _, out _);
                if (styled >= 0)
                {
                    return styled;
                }
            }

            int best = Best(openings, facts, 0, out int bestTags, out int generic);
            if (best >= 0 && bestTags > 0 && generic >= 0 && !context.Rng.Chance(context.Parameters.Get(_ai.OperationsParameters.OpeningPlanning)))
            {
                return generic;
            }

            return best;
        }

        private static int Best(AiOpeningCatalog openings, AiOpeningTags facts, int style, out int bestTags, out int generic)
        {
            int best = -1;
            bestTags = -1;
            generic = -1;
            for (int i = 0; i < openings.Count; i++)
            {
                AiOpeningTags tags = openings[i].Tags;
                if (openings[i].Style != style || (tags & facts) != tags)
                {
                    continue;
                }

                int count = Bits((int)tags);
                if (count == 0 && generic < 0)
                {
                    generic = i;
                }

                if (count > bestTags)
                {
                    bestTags = count;
                    best = i;
                }
            }

            return best;
        }

        private AiOpeningTags Facts(in AiContext context)
        {
            AiOpeningTags facts = AiOpeningTags.None;
            TribeMapFacts map = context.TribeMap;
            int close = context.Parameters.Get(_ai.OperationsParameters.CloseEnemyCells);
            bool foot = false;
            for (int i = 0; i < map.ApproachCount; i++)
            {
                ref readonly Approach approach = ref map.ApproachAt(i);
                if (approach.Domain == MoveDomain.Foot)
                {
                    foot = true;
                    if (approach.DistanceCells < close)
                    {
                        facts |= AiOpeningTags.CloseEnemy;
                    }
                }
            }

            if (map.ApproachCount > 0 && !foot)
            {
                facts |= AiOpeningTags.Island;
            }

            if (_ai.Wood.Scarcity == WoodScarcity.Scarce || _ai.Wood.Scarcity == WoodScarcity.Depleted)
            {
                facts |= AiOpeningTags.LowWood;
            }

            if (Count(context, BuildingRoles.None) == 0)
            {
                facts |= AiOpeningTags.NoBuildings;
            }

            return facts;
        }

        private bool BaseAttacked()
        {
            Knowledge.ThreatList threats = _ai.Threats;
            for (int i = 0; i < threats.Count; i++)
            {
                if (threats.At(i).Kind == Knowledge.ThreatKind.BaseAttack)
                {
                    return true;
                }
            }

            return false;
        }

        // Puts back what the running step changed, then applies step `step`.
        private void Enter(in AiContext context, AiOpening opening, int step)
        {
            Restore(context);
            _step = step;
            AiParameters parameters = context.Parameters;
            var settings = opening.Steps[step].Settings;
            for (int i = 0; i < settings.Count && _held < MaxSettings; i++)
            {
                int index = parameters.Catalog.IndexOf(settings[i].Id);
                if (index < 0)
                {
                    continue;
                }

                _index[_held] = index;
                _wasSet[_held] = parameters.IsSet(index, AiParameterLayer.Character);
                _saved[_held] = parameters.GetLayer(index, AiParameterLayer.Character);
                _held++;
                parameters.Set(index, AiParameterLayer.Character, settings[i].Value);
            }
        }

        private void Restore(in AiContext context)
        {
            for (int i = _held - 1; i >= 0; i--)
            {
                if (_wasSet[i])
                {
                    context.Parameters.Set(_index[i], AiParameterLayer.Character, _saved[i]);
                }
                else
                {
                    context.Parameters.Reset(_index[i], AiParameterLayer.Character);
                }
            }

            _held = 0;
        }

        private void HandOver(in AiContext context)
        {
            Restore(context);
            _opening = -1;
            _step = -1;
        }

        private static bool Met(in AiContext context, AiOpeningStep step) =>
            Count(context, BuildingRoles.Housing) >= step.Huts && Count(context, BuildingRoles.Training) >= step.TrainingBuildings
            && Soldiers(context, out int people) >= step.Soldiers && people >= step.People;

        // Own finished buildings with every role in `role` (None = all).
        private static int Count(in AiContext context, BuildingRoles role)
        {
            IWorldView view = context.View;
            EntityPoolView<BuildingData> buildings = view.Entities.Buildings;
            int count = 0;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (buildings.IsAliveSlot(slot) && buildings.Read(slot).Owner == context.Tribe && buildings.Read(slot).Phase == BuildingPhase.Active
                    && view.Definitions.Building(buildings.Read(slot).Definition).Has(role))
                {
                    count++;
                }
            }

            return count;
        }

        private static int Soldiers(in AiContext context, out int people)
        {
            Roster.OwnUnits own = context.Units;
            people = own.Count;
            return people - own.CountOf(Roster.UnitRoleMask.Brave | Roster.UnitRoleMask.Shaman);
        }

        private static int Bits(int value)
        {
            int count = 0;
            while (value != 0)
            {
                count += value & 1;
                value >>= 1;
            }

            return count;
        }

        private sealed class OpeningsFactory : IAiModuleFactory
        {
            public IAiModule Create(TribeAi ai) => new OpeningsModule(ai);
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        public void WriteState(StateWriter writer)
        {
            writer.AddArray(_index);
            writer.AddArray(_saved);
            writer.AddArray(_wasSet);
            writer.Add(_held);
            writer.Add(_opening);
            writer.Add(_step);
            writer.Add(_startTick);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        public void ReadState(StateReader reader)
        {
            reader.ReadArray(_index.AsSpan());
            reader.ReadArray(_saved.AsSpan());
            reader.ReadArray(_wasSet.AsSpan());
            _held = reader.ReadInt();
            _opening = reader.ReadInt();
            _step = reader.ReadInt();
            _startTick = reader.ReadLong();
        }
    }
}
