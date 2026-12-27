using System;
using System.Collections.Generic;
using Populous.Core.Diagnostics;
using Populous.Core.Identity;
using Populous.Data.Definitions;
using Populous.Data.Levels;
using Populous.Data.Replays;
using Populous.Data.Timing;
using Populous.Simulation.Commands;
using Populous.Simulation.Diagnostics;
using Populous.Simulation.Matches;
using Populous.Simulation.Session;

namespace Populous.Simulation.Replays
{
    /// <summary>
    /// Plays a <see cref="ReplayDocument"/> back on a fresh match (plan F4.7): the recorded simulation commands are put
    /// in the queue at their ticks with their origin and sequence, so they apply in the same order; the hash is
    /// checkpointed with the same period and compared with the recorded one. Session commands (pause, speed, step)
    /// change no state; they are skipped unless <see cref="ApplySessionCommands"/> is called to reproduce them.
    /// </summary>
    public sealed class ReplayPlayer
    {
        private readonly Match _match;
        private readonly ReplayDocument _replay;
        private readonly HashTimeline _timeline;
        private readonly List<CommandRecord> _sessionCommands = new List<CommandRecord>();
        private int _nextSession;
        private int _checked;
        private bool _hasFinalResult;
        private ReplayVerification _finalResult;

        private ReplayPlayer(Match match, ReplayDocument replay, CommandKind[] kinds)
        {
            _match = match;
            _replay = replay;
            _timeline = new HashTimeline(replay.Checkpoints.Count + 1, replay.CheckpointEvery);
            CommandExecutor commands = match.Commands;
            for (int i = 0; i < replay.Commands.Count; i++)
            {
                ReplayCommand command = replay.Commands[i];
                var payload = new CommandPayload { A = command.A, B = command.B, C = command.C, D = command.D };
                var origin = new CommandOrigin(TribeId.FromRaw(command.Tribe), (CommandSource)command.Source);
                CommandKind kind = kinds[command.NameIndex];
                var record = new CommandRecord(command.Tick, origin, command.Sequence, kind, payload, 0, command.BlobSpan.Length);
                if (commands.Registry.GetHandler(kind).Scope == CommandScope.Session)
                {
                    _sessionCommands.Add(record);
                }
                else
                {
                    commands.Queue.Insert(record, command.BlobSpan);
                }
            }

            match.Loop.AttachTimeline(_timeline);
        }

        /// <summary>The replay played.</summary>
        public ReplayDocument Replay => _replay;

        /// <summary>The match it plays on.</summary>
        public Match Match => _match;

        /// <summary>True once the match reached the replay's last tick.</summary>
        public bool IsFinished => _match.View.Tick >= _replay.EndTick;

        /// <summary>The setup a replay must be played with: its level (checked), the definitions, its seed, rate, cheats and match options.</summary>
        public static MatchSetup SetupFor(ReplayDocument replay, LevelDefinition level, GameDefinitions definitions)
        {
            if (replay == null)
            {
                throw new ArgumentNullException(nameof(replay));
            }

            ReplayHeader header = replay.Header;
            return new MatchSetup(level, definitions, header.Seed, new TickRate(header.TicksPerSecond), header.CheatsAllowed,
                new MatchOptions(header.SelectionBoxMaxSideUnits), header.Looks);
        }

        /// <summary>A new match built for <paramref name="replay"/> (<see cref="SetupFor"/>).</summary>
        public static Match CreateMatch(ReplayDocument replay, LevelDefinition level, GameDefinitions definitions, ILog log) =>
            MatchFactory.Create(SetupFor(replay, level, definitions), log);

        /// <summary>
        /// Checks that <paramref name="replay"/> can be played on <paramref name="match"/> (same level and content,
        /// seed, rate and cheats; tick 0; every command name known) and, if so, prepares the player.
        /// </summary>
        public static ReplayVerification TryCreate(ReplayDocument replay, Match match, out ReplayPlayer player)
        {
            player = null;
            if (replay == null)
            {
                throw new ArgumentNullException(nameof(replay));
            }

            if (match == null)
            {
                throw new ArgumentNullException(nameof(match));
            }

            ReplayHeader header = replay.Header;
            MatchSetup setup = match.Setup;
            if (header.LevelId != setup.Level.Id)
            {
                return ReplayVerification.Refused("recorded on level \"" + header.LevelId + "\", not \"" + setup.Level.Id + "\"");
            }

            if (header.LevelHash != setup.LevelHash)
            {
                return ReplayVerification.Refused("level \"" + header.LevelId + "\" changed since the replay was recorded");
            }

            if (header.Seed != setup.Seed || header.TicksPerSecond != setup.Rate.TicksPerSecond || header.CheatsAllowed != setup.CheatsAllowed)
            {
                return ReplayVerification.Refused("the match was not built from this replay's seed, tick rate and cheats");
            }

            if (!(header.Looks ?? Populous.Data.Looks.MatchTribeLooks.Classic).Equals(setup.Looks))
            {
                return ReplayVerification.Refused("the match was not built with this replay's tribe looks");
            }

            if (match.View.Tick != 0)
            {
                return ReplayVerification.Refused("a replay plays from tick 0");
            }

            CommandRegistry registry = match.Commands.Registry;
            var kinds = new CommandKind[replay.CommandNames.Count];
            for (int i = 0; i < kinds.Length; i++)
            {
                if (!registry.TryGetKind(replay.CommandNames[i], out kinds[i]))
                {
                    return ReplayVerification.Refused("unknown command \"" + replay.CommandNames[i] + "\"");
                }
            }

            player = new ReplayPlayer(match, replay, kinds);
            return ReplayVerification.InProgress();
        }

        /// <summary>
        /// Reproduces the recorded pauses, speeds and steps: applies to <paramref name="session"/> the session commands
        /// recorded for ticks up to the current one. Call once per frame before the session advances (viewer option).
        /// </summary>
        public void ApplySessionCommands(MatchSession session)
        {
            if (session == null)
            {
                throw new ArgumentNullException(nameof(session));
            }

            long tick = _match.View.Tick;
            while (_nextSession < _sessionCommands.Count && _sessionCommands[_nextSession].Tick <= tick)
            {
                _match.Commands.ApplyNow(_sessionCommands[_nextSession], ReadOnlySpan<byte>.Empty, _match.World, session, _match.Events);
                _nextSession++;
            }
        }

        /// <summary>
        /// Compares the checkpoints reached so far, and the final hash once the match is exactly at the replay's end
        /// (the result is kept: ticks run afterwards do not change it). Stop the session there
        /// (<see cref="MatchSession.StopAtTick"/> = <see cref="ReplayDocument.EndTick"/>).
        /// </summary>
        public ReplayVerification Verify()
        {
            if (_hasFinalResult)
            {
                return _finalResult;
            }

            IReadOnlyList<ReplayCheckpoint> recorded = _replay.Checkpoints;
            int n = _timeline.Count < recorded.Count ? _timeline.Count : recorded.Count;
            for (; _checked < n; _checked++)
            {
                if (_timeline.TickAt(_checked) != recorded[_checked].Tick || _timeline.HashAt(_checked) != recorded[_checked].Hash)
                {
                    _finalResult = ReplayVerification.Diverged(recorded[_checked].Tick);
                    _hasFinalResult = true;
                    return _finalResult;
                }
            }

            if (!IsFinished)
            {
                return ReplayVerification.InProgress();
            }

            if (_match.View.Tick != _replay.EndTick)
            {
                return ReplayVerification.Refused("the match ran past the replay's end (tick " + _replay.EndTick + ") before it was checked");
            }

            _finalResult = _match.View.ComputeHash() == _replay.FinalHash
                ? ReplayVerification.Identical()
                : ReplayVerification.Diverged(_replay.EndTick);
            _hasFinalResult = true;
            return _finalResult;
        }

        /// <summary>Runs the match tick by tick to the replay's end and verifies it (tests, headless checks).</summary>
        public ReplayVerification RunToEnd()
        {
            while (!IsFinished)
            {
                _match.Step();
                if (_match.View.Tick % _replay.CheckpointEvery != 0)
                {
                    continue;
                }

                ReplayVerification partial = Verify();
                if (partial.Status == ReplayStatus.Diverged)
                {
                    return partial;
                }
            }

            return Verify();
        }
    }
}
