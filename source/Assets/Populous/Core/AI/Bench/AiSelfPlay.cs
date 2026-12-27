using System;
using Populous.AI.Operations;
using Populous.AI.Tactics;
using Populous.Core.Diagnostics;
using Populous.Data.Levels;
using Populous.Data.Timing;
using Populous.Core.Identity;
using Populous.Data.Definitions;
using Populous.Simulation.Matches;

namespace Populous.AI.Bench
{
    /// <summary>
    /// A headless match with the AI playing every computer tribe (plan F15.12 self-play bench): <see cref="Step"/> runs one
    /// tick (the caller times it); every <see cref="SampleTicks"/> it samples each tribe (<see cref="AiSelfPlayTribe"/>:
    /// people, buildings, waves, tasks, the longest stretch without a new task) and the longest stretch in which no tribe
    /// made one (a stall). The world and AI hashes give the determinism check.
    /// </summary>
    public sealed class AiSelfPlay
    {
        /// <summary>Ticks between two samples (1 s).</summary>
        public const int SampleTicks = 48;

        private readonly AiExtension _extension;
        private readonly AiSelfPlayTribe[] _tribes;
        private readonly long[] _lastAdded;
        private readonly long[] _idleSince;
        private long _stallSince;

        /// <summary>Builds the match of <paramref name="level"/> with the AI of <paramref name="setup"/> on its computer tribes.</summary>
        public AiSelfPlay(LevelDefinition level, GameDefinitions definitions, AiSetup setup, ulong seed, ILog log)
        {
            _extension = new AiExtension(setup);
            Match = MatchFactory.Create(
                new MatchSetup(level, definitions, seed, TickRate.Default, false) { Extensions = new IMatchExtension[] { _extension } }, log);
            int count = _extension.System.Count;
            _tribes = new AiSelfPlayTribe[count];
            _lastAdded = new long[count];
            _idleSince = new long[count];
            for (int i = 0; i < count; i++)
            {
                _tribes[i].Tribe = _extension.System.At(i).Tribe;
                _tribes[i].FirstSoldierTick = -1;
            }

        }

        /// <summary>The match.</summary>
        public Match Match { get; }

        /// <summary>The AI.</summary>
        public AiSystem Ai => _extension.System;

        /// <summary>Ticks run.</summary>
        public long Ticks { get; private set; }

        /// <summary>Tribes the AI plays.</summary>
        public int TribeCount => _tribes.Length;

        /// <summary>Longest stretch, in ticks, in which no living AI tribe made a new task.</summary>
        public long LongestStallTicks { get; private set; }

        /// <summary>What tribe <paramref name="index"/> did so far (as of the last sample).</summary>
        public AiSelfPlayTribe Tribe(int index) => _tribes[index];

        /// <summary>One tick (events cleared afterwards, as the app does between frames).</summary>
        public void Step()
        {
            Match.Step();
            Match.Events.Clear();
            Ticks++;
            if (Ticks % SampleTicks == 0)
            {
                Sample();
            }
        }

        /// <summary><paramref name="ticks"/> ticks.</summary>
        public void Run(int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                Step();
            }
        }

        private void Sample()
        {
            bool anyActed = false;
            bool anyAlive = false;
            for (int i = 0; i < _tribes.Length; i++)
            {
                TribeAi ai = _extension.System.At(i);
                ref AiSelfPlayTribe tribe = ref _tribes[i];
                ref readonly Knowledge.AiWorldCensus.TribeTotals totals = ref ai.Knowledge.Own;
                tribe.People = totals.People;
                tribe.PeakPeople = Math.Max(tribe.PeakPeople, totals.People);
                tribe.Buildings = totals.Buildings;
                tribe.Alive = totals.People > 0;
                tribe.Tasks = ai.Tasks.Added;
                if (ai.Module(AiModuleId.Military) is MilitaryModule military)
                {
                    tribe.Waves = military.Waves;
                }

                tribe.TacticRuns = TacticRuns(ai);
                SampleUnits(ai, ref tribe, Ticks);
                bool acted = ai.Tasks.Added != _lastAdded[i];
                _lastAdded[i] = ai.Tasks.Added;
                if (acted || !tribe.Alive)
                {
                    _idleSince[i] = Ticks;
                }

                tribe.LongestIdleTicks = Math.Max(tribe.LongestIdleTicks, Ticks - _idleSince[i]);
                anyActed |= acted && tribe.Alive;
                anyAlive |= tribe.Alive;
            }

            if (anyActed || !anyAlive)
            {
                _stallSince = Ticks;
            }

            LongestStallTicks = Math.Max(LongestStallTicks, Ticks - _stallSince);
        }

        private const long MinuteTicks = SampleTicks * 60;

        // Population milestones, soldiers and idle braves (strategy bible §13.7 diagnostics).
        private static void SampleUnits(TribeAi ai, ref AiSelfPlayTribe tribe, long ticks)
        {
            if (ticks == 2 * MinuteTicks)
            {
                tribe.PeopleAt2Min = tribe.People;
            }
            else if (ticks == 4 * MinuteTicks)
            {
                tribe.PeopleAt4Min = tribe.People;
            }
            else if (ticks == 8 * MinuteTicks)
            {
                tribe.PeopleAt8Min = tribe.People;
            }

            Roster.OwnUnits units = ai.Units;
            tribe.Soldiers = units.CountOf(Roster.UnitRoleMask.Soldiers);
            if (tribe.Soldiers > 0 && tribe.FirstSoldierTick < 0)
            {
                tribe.FirstSoldierTick = ticks;
            }

            for (int u = 0; u < units.Count; u++)
            {
                ref readonly Roster.OwnUnit unit = ref units.At(u);
                if (unit.Role != UnitRole.Brave)
                {
                    continue;
                }

                tribe.BraveSamples++;
                if (unit.IsIdleOutside)
                {
                    tribe.IdleBraveSamples++;
                }
            }
        }

        // Tactic runs that ended with a result (TacticStats tries over every tactic and enemy).
        private static int TacticRuns(TribeAi ai)
        {
            if (!(ai.Module(AiModuleId.Tactics) is TacticsModule tactics))
            {
                return 0;
            }

            int runs = 0;
            for (int t = 1; t < TacticLibrary.Count; t++)
            {
                for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
                {
                    runs += tactics.Stats.Tries((TacticId)t, TribeId.FromRaw(raw));
                }
            }

            return runs;
        }
    }
}
