using System;
using System.Collections.Generic;
using Populous.Data.Replays;
using Populous.Simulation.Commands;
using Populous.Simulation.Diagnostics;
using Populous.Simulation.Matches;

namespace Populous.Simulation.Replays
{
    /// <summary>
    /// Records a match from tick 0 (plan F4.7): every applied command (it is an <see cref="IAppliedCommandListener"/>)
    /// and a hash checkpoint every <c>checkpointEvery</c> ticks; <see cref="Finish"/> returns the
    /// <see cref="ReplayDocument"/>. Lists are preallocated, so recording costs nothing per quiet tick.
    /// </summary>
    public sealed class ReplayRecorder : IAppliedCommandListener
    {
        /// <summary>Default distance between checkpoints: one second at 48 ticks per second.</summary>
        public const int DefaultCheckpointEvery = 48;

        private readonly Match _match;
        private readonly string _gameVersion;
        private readonly List<ReplayCommand> _commands;
        private readonly HashTimeline _timeline;
        private readonly bool _spectating;
        private readonly bool _inlineLevel;
        private bool _recording;

        /// <summary>Starts recording <paramref name="match"/>, which must not have run any tick yet; <paramref name="spectating"/>: an all-AI match watched;
        /// <paramref name="inlineLevel"/>: the replay carries the level, which cannot be read back by its id (F19.7 P15).</summary>
        /// <exception cref="InvalidOperationException">The match already ran ticks: a replay starts at tick 0.</exception>
        public ReplayRecorder(Match match, string gameVersion, int checkpointEvery = DefaultCheckpointEvery, int expectedCommands = 1024,
            int expectedCheckpoints = 3600, bool spectating = false, bool inlineLevel = false)
        {
            _spectating = spectating;
            _inlineLevel = inlineLevel;
            _match = match ?? throw new ArgumentNullException(nameof(match));
            if (match.View.Tick != 0)
            {
                throw new InvalidOperationException("a replay is recorded from tick 0");
            }

            _gameVersion = gameVersion ?? string.Empty;
            _commands = new List<ReplayCommand>(expectedCommands);
            _timeline = new HashTimeline(expectedCheckpoints, checkpointEvery);
            Start();
        }

        private ReplayRecorder(Match match, string gameVersion, ReplayDocument recorded)
        {
            _match = match;
            _gameVersion = gameVersion ?? string.Empty;
            _spectating = recorded.Header.Spectating;
            _inlineLevel = recorded.Header.Level != null;
            _commands = new List<ReplayCommand>(Math.Max(1024, recorded.Commands.Count * 2));
            for (int i = 0; i < recorded.Commands.Count; i++)
            {
                _commands.Add(recorded.Commands[i]);
            }

            _timeline = new HashTimeline(Math.Max(3600, recorded.Checkpoints.Count * 2), recorded.CheckpointEvery);
            for (int i = 0; i < recorded.Checkpoints.Count; i++)
            {
                _timeline.Record(recorded.Checkpoints[i].Tick, recorded.Checkpoints[i].Hash);
            }

            Start();
        }

        /// <summary>
        /// Goes on recording a match loaded from a save (plan F17.3 §3.6 S.6): <paramref name="recorded"/> is the replay
        /// up to the saved tick (<see cref="Snapshot"/> at save time); the result's <see cref="Finish"/> is the replay
        /// from tick 0, as if the match had never been interrupted.
        /// </summary>
        /// <exception cref="InvalidOperationException">The match is not at the replay's end tick, or the commands differ.</exception>
        public static ReplayRecorder Resume(Match match, string gameVersion, ReplayDocument recorded)
        {
            if (match == null)
            {
                throw new ArgumentNullException(nameof(match));
            }

            if (recorded == null)
            {
                throw new ArgumentNullException(nameof(recorded));
            }

            if (match.View.Tick != recorded.EndTick)
            {
                throw new InvalidOperationException(
                    $"the replay ends at tick {recorded.EndTick}, the match is at tick {match.View.Tick}");
            }

            CommandRegistry registry = match.Commands.Registry;
            if (registry.Count != recorded.CommandNames.Count)
            {
                throw new InvalidOperationException("the replay was recorded with other commands");
            }

            for (int i = 0; i < registry.Count; i++)
            {
                if (registry.NameOf(new CommandKind((ushort)(i + 1))) != recorded.CommandNames[i])
                {
                    throw new InvalidOperationException($"the replay's command {i + 1} is '{recorded.CommandNames[i]}'");
                }
            }

            return new ReplayRecorder(match, gameVersion, recorded);
        }

        private void Start()
        {
            _match.Commands.AddListener(this);
            _match.Loop.AttachTimeline(_timeline);
            _recording = true;
        }

        /// <summary>True until <see cref="Finish"/>.</summary>
        public bool IsRecording => _recording;

        /// <summary>Commands recorded so far.</summary>
        public int CommandCount => _commands.Count;

        /// <inheritdoc />
        public void OnApplied(in CommandRecord record, ReadOnlySpan<byte> blob)
        {
            if (!_recording)
            {
                return;
            }

            // Recorded at the tick it took effect: a simulation command's own tick (applied while that tick runs), the
            // next tick to run for a session command (applied at once, even when submitted for a later tick). The
            // list stays in tick order, as the file requires.
            CommandPayload p = record.Payload;
            byte[] bytes = blob.IsEmpty ? null : blob.ToArray();
            _commands.Add(new ReplayCommand(_match.View.Tick, record.Kind.Value - 1, record.Origin.Tribe.Raw, (byte)record.Origin.Source,
                record.Sequence, p.A, p.B, p.C, p.D, bytes));
        }

        /// <summary>Stops recording and returns the replay up to the current tick.</summary>
        public ReplayDocument Finish()
        {
            if (!_recording)
            {
                throw new InvalidOperationException("the recording is already finished");
            }

            _recording = false;
            _match.Commands.RemoveListener(this);
            _match.Loop.DetachTimeline(_timeline);
            return Build();
        }

        /// <summary>The replay up to the current tick, recording going on (what a save keeps, plan F17.3 S.6).</summary>
        public ReplayDocument Snapshot()
        {
            if (!_recording)
            {
                throw new InvalidOperationException("the recording is finished");
            }

            return Build();
        }

        private ReplayDocument Build()
        {
            MatchSetup setup = _match.Setup;
            var header = new ReplayHeader(_gameVersion, setup.Level.Id, setup.LevelHash, setup.Seed, setup.Rate.TicksPerSecond,
                setup.CheatsAllowed, setup.Options.SelectionBoxMaxSideUnits, setup.Looks, setup.Skirmish, _spectating,
                _inlineLevel ? setup.Level : null);
            CommandRegistry registry = _match.Commands.Registry;
            var names = new string[registry.Count];
            for (int i = 0; i < names.Length; i++)
            {
                names[i] = registry.NameOf(new CommandKind((ushort)(i + 1)));
            }

            var checkpoints = new ReplayCheckpoint[_timeline.Count];
            for (int i = 0; i < checkpoints.Length; i++)
            {
                checkpoints[i] = new ReplayCheckpoint(_timeline.TickAt(i), _timeline.HashAt(i));
            }

            return new ReplayDocument(header, names, _commands.ToArray(), _timeline.EveryTicks, checkpoints, _match.View.Tick,
                _match.View.ComputeHash());
        }
    }
}
