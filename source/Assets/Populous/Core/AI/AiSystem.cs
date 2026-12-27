using System;
using System.Collections.Generic;
using Populous.AI.Knowledge;
using Populous.AI.Parameters;
using Populous.Core.Diagnostics;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Simulation;
using Populous.Simulation.Commands;
using Populous.Simulation.Events;
using Populous.Simulation.Loop;

namespace Populous.AI
{
    /// <summary>
    /// Runs the AI of every computer tribe (AI design, module "frame"). Registered after the standard systems (and later
    /// right after the script system), it runs every tick: each enabled AI sees the tick's events; each tribe whose turn is
    /// due (<see cref="AiSchedule.IsTribeTurn"/>) thinks; a tribe no longer standing is defeated. AIs only read the world
    /// and only send commands (for the next tick), so replays, the world hash and lockstep need no special case.
    /// <para>The AI state has its own hash (<see cref="AppendTo"/>), kept out of the world hash so replays, which carry the
    /// AI's commands and do not run the AI, still verify.</para>
    /// </summary>
    public sealed class AiSystem : ISimSystem, IStateHashable, ISavedState
    {
        private readonly IWorldView _view;
        private readonly SimEventBuffer _events;
        private readonly TribeAi[] _byTribe = new TribeAi[TribeId.MaxTribes + 1];
        private readonly TribeAi[] _ais;
        private readonly Populous.Simulation.Visibility.IFogCheats _fogCheats;

        /// <summary>
        /// Creates the AIs of <paramref name="tribes"/> (in tribe order); <paramref name="fog"/> = the level has fog of war
        /// (sight and memory then limit what they know of enemies).
        /// </summary>
        public AiSystem(AiSetup setup, IWorldView view, SimEventBuffer events, ISequencedCommandSink commands, ulong seed,
            IReadOnlyList<TribeId> tribes, bool fog = false, ILog log = null, Populous.Simulation.Visibility.IFogCheats fogCheats = null)
        {
            _fogCheats = fogCheats;
            if (setup == null)
            {
                throw new ArgumentNullException(nameof(setup));
            }

            if (tribes == null)
            {
                throw new ArgumentNullException(nameof(tribes));
            }

            _view = view ?? throw new ArgumentNullException(nameof(view));
            _events = events ?? throw new ArgumentNullException(nameof(events));
            if (commands == null)
            {
                throw new ArgumentNullException(nameof(commands));
            }

            var mapIds = new AiMapParameters(setup.Catalog);
            Shared = new AiShared(view, fog, log, null, setup.Catalog[mapIds.AnalysisCellsPerTick].Default,
                setup.Catalog[mapIds.ResourceTicks].Default, setup.Catalog[mapIds.ChokeWidth].Default, setup.Catalog[mapIds.NeckWidth].Default);
            var list = new List<TribeAi>(tribes.Count);
            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                for (int i = 0; i < tribes.Count; i++)
                {
                    if (tribes[i].Raw == raw && _byTribe[raw] == null)
                    {
                        var ai = new TribeAi(tribes[i], setup, view, commands, seed, Shared);
                        _byTribe[raw] = ai;
                        list.Add(ai);
                    }
                }
            }

            _ais = list.ToArray();
        }

        /// <inheritdoc />
        public string Name => "ai";

        /// <summary>What the AIs share (content index, census, sight).</summary>
        public AiShared Shared { get; }

        /// <summary>Number of tribes with an AI.</summary>
        public int Count => _ais.Length;

        /// <summary>The AI at <paramref name="index"/> (tribe order).</summary>
        public TribeAi At(int index) => _ais[index];

        /// <summary>The AI of <paramref name="tribe"/>, or null when the tribe has none.</summary>
        public TribeAi For(TribeId tribe) => tribe.IsNeutral ? null : _byTribe[tribe.Raw];

        /// <summary>Switches the decision trace of every AI (console, overlay).</summary>
        public bool TraceEnabled
        {
            set
            {
                for (int i = 0; i < _ais.Length; i++)
                {
                    _ais[i].Trace.Enabled = value;
                }
            }
        }

        /// <inheritdoc />
        public void Tick(SimContext context)
        {
            long tick = context.Tick;
            ReadOnlySpan<SimEvent> events = _events.Events;
            int first = FirstOfTick(events, tick);
            for (int e = first; e < events.Length; e++)
            {
                if (events[e].Kind == SimEventKinds.TerrainChanged)
                {
                    Shared.Analyzer.MarkTerrainChanged();
                }
            }

            Shared.Analyzer.Step(_view);
            for (int i = 0; i < _ais.Length; i++)
            {
                TribeAi ai = _ais[i];
                if (!ai.Enabled)
                {
                    continue;
                }

                ai.BeginTick();
                // The seeThroughFog cheat: the tribe plays as with no fog, its orders included.
                _fogCheats?.SetIgnoresFog(ai.Tribe, ai.Parameters.Get(ai.KnowledgeParameters.SeeThroughFog) != 0);
                var aiContext = new AiContext(ai, _view, tick);
                if (!_view.Tribes.IsStanding(ai.Tribe))
                {
                    ai.Defeat(aiContext);
                    continue;
                }

                for (int e = first; e < events.Length; e++)
                {
                    ai.Observe(events[e], aiContext);
                }

                // Armageddon runs the tribes itself: the computer's turn is skipped.
                if (ai.Enabled && !_view.Armageddon.IsActive && AiSchedule.IsTribeTurn(tick, ai.Tribe.Index, ai.TurnTicks))
                {
                    ai.Think(aiContext);
                }
            }
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            Shared.Analyzer.AppendTo(ref hasher);
            Shared.Allies.AppendTo(ref hasher);
            hasher.Add(_ais.Length);
            for (int i = 0; i < _ais.Length; i++)
            {
                _ais[i].AppendTo(ref hasher);
            }
        }

        /// <summary>The AI state hash alone (determinism tests).</summary>
        public uint ComputeHash()
        {
            var hasher = new StateHasher(0);
            AppendTo(ref hasher);
            return hasher.Finish();
        }

        // The buffer is cleared between frames, which may hold several ticks: only this tick's events (its tail) are
        // certain to be there, so they are the only ones the AI reads.
        private static int FirstOfTick(ReadOnlySpan<SimEvent> events, long tick)
        {
            int first = events.Length;
            while (first > 0 && events[first - 1].Tick == tick)
            {
                first--;
            }

            return first;
        }

        /// <summary>
        /// Writes the AI state (plan F17.3 S.4): what the AIs share, then each AI in tribe order, then the AI hash, which
        /// <see cref="ReadState"/> checks. The AIs themselves are built from the match setup, so only their state is saved.
        /// </summary>
        public void WriteState(StateWriter writer)
        {
            Shared.WriteState(writer);
            writer.Add(_ais.Length);
            for (int i = 0; i < _ais.Length; i++)
            {
                writer.Add(_ais[i].Tribe);
                writer.BeginBlock("tribe-ai", TribeAi.SaveVersion);
                _ais[i].WriteState(writer);
                writer.EndBlock();
            }

            writer.Add(ComputeHash());
        }

        /// <summary>Overwrites the AI state with what <see cref="WriteState"/> wrote; refuses another set of AIs or a hash mismatch.</summary>
        public void ReadState(StateReader reader)
        {
            Shared.ReadState(reader);
            reader.ExpectCount(_ais.Length);
            for (int i = 0; i < _ais.Length; i++)
            {
                TribeId tribe = reader.ReadTribeId();
                if (tribe != _ais[i].Tribe)
                {
                    throw new StateFormatException("the save has an AI for tribe " + tribe + " where the match has " + _ais[i].Tribe);
                }

                ushort version = reader.EnterBlock("tribe-ai");
                if (version < TribeAi.OldestSaveVersion || version > TribeAi.SaveVersion)
                {
                    throw new StateFormatException("block 'tribe-ai' has layout version " + version + ", this build reads "
                        + TribeAi.OldestSaveVersion + "-" + TribeAi.SaveVersion);
                }

                _ais[i].ReadState(reader, version);
                reader.LeaveBlock();
            }

            uint saved = reader.ReadUInt();
            uint restored = ComputeHash();
            if (reader.VerifyHashes && restored != saved)
            {
                throw new StateFormatException("the restored AI hash " + restored.ToString("x8") + " is not the saved " + saved.ToString("x8"));
            }
        }
    }
}
