using System;
using System.Globalization;
using Populous.Core.Diagnostics;
using Populous.Core.Identity;
using Populous.Simulation;
using Populous.Simulation.Commands;
using Populous.Simulation.Commands.Debug;
using Populous.Simulation.Commands.Session;
using Populous.Simulation.Session;
using QFSW.QC;
using ILog = Populous.Core.Diagnostics.ILog;

namespace Populous.DevConsole.Simulation
{
    /// <summary>
    /// The simulation's developer console commands (plan F4.9, ARCHITECTURE §4.1): a plain class with its dependencies
    /// by constructor, registered in Quantum Console's registry by the composition root while a match runs. Everything
    /// that changes the match is submitted to the <see cref="ICommandSink"/> as a command (source DevConsole, the human
    /// tribe), so it is ordered, validated, recorded in replays and refused when cheats are off. Reads go to the
    /// world's view. The returned strings are console output (allocation is fine here).
    /// </summary>
    public sealed class SimulationConsoleCommands
    {
        private readonly ICommandSink _sink;
        private readonly IWorldView _world;
        private readonly MatchSession _session;
        private readonly ILog _log;
        private readonly ConsoleTribe _local;

        /// <summary>
        /// Commands for the match seen through <paramref name="world"/> and driven by <paramref name="session"/>, sent for the
        /// tribe of <paramref name="local"/> (null: tribe 1).
        /// </summary>
        public SimulationConsoleCommands(ICommandSink sink, IWorldView world, MatchSession session, ILog log, ConsoleTribe local = null)
        {
            _local = local;
            _sink = sink ?? throw new ArgumentNullException(nameof(sink));
            _world = world ?? throw new ArgumentNullException(nameof(world));
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _log = log ?? throw new ArgumentNullException(nameof(log));
        }

        /// <summary>Origin of the commands typed here: the console, for the local tribe.</summary>
        public CommandOrigin Origin => new CommandOrigin(_local?.Tribe ?? TribeId.FromRaw(1), CommandSource.DevConsole);

        /// <summary>Pauses or resumes.</summary>
        [Command("sim.pause", "Pauses or resumes the match", MonoTargetType.Registry)]
        public string Pause() => Pause(!_session.IsPaused);

        /// <summary>Pauses (true) or resumes (false).</summary>
        [Command("sim.pause", "Pauses (true) or resumes (false) the match", MonoTargetType.Registry)]
        public string Pause(bool paused) => Report(_sink.Submit(new SetPausedCommand(paused), Origin), paused ? "pause" : "resume");

        /// <summary>Sets the game speed: 1 … 5, or 6 … 33 when cheats are on.</summary>
        [Command("sim.speed", "Game speed 1-5 (6-33 are debug speeds, cheats only)", MonoTargetType.Registry)]
        public string Speed(int multiplier) =>
            Report(_sink.Submit(new SetGameSpeedCommand(multiplier), Origin), "speed x" + multiplier.ToString(CultureInfo.InvariantCulture));

        /// <summary>Pauses and runs <paramref name="ticks"/> ticks, one per frame.</summary>
        [Command("sim.step", "Pauses and runs that many ticks (1-4800), one per frame", MonoTargetType.Registry)]
        public string Step(int ticks = 1) =>
            Report(_sink.Submit(new StepTicksCommand(ticks), Origin), "step " + ticks.ToString(CultureInfo.InvariantCulture));

        /// <summary>The current tick and state hash.</summary>
        [Command("sim.hash", "The current tick and state hash", MonoTargetType.Registry)]
        public string Hash() =>
            "tick " + _world.Tick.ToString(CultureInfo.InvariantCulture) + ": " + _world.ComputeHash().ToString("x8", CultureInfo.InvariantCulture);

        /// <summary>Tick, speed, pause and the world's counters.</summary>
        [Command("sim.stats", "Tick, speed, pause, cheats and the world's counters", MonoTargetType.Registry)]
        public string Stats() =>
            "tick " + _world.Tick.ToString(CultureInfo.InvariantCulture)
            + ", " + (_session.IsPaused ? "paused" : "running") + " at x" + _session.Speed.Multiplier.ToString(CultureInfo.InvariantCulture)
            + (_session.PendingSteps > 0 ? ", " + _session.PendingSteps.ToString(CultureInfo.InvariantCulture) + " steps pending" : string.Empty)
            + ", " + _world.Rate.TicksPerSecond.ToString(CultureInfo.InvariantCulture) + " ticks/s"
            + (_session.Match.Commands.CheatsAllowed ? ", cheats on" : ", cheats off")
            + ", entities " + _world.EntityCount.ToString(CultureInfo.InvariantCulture)
            + ", map " + _world.Map.Metrics.CellsPerSide.ToString(CultureInfo.InvariantCulture) + " cells"
            + ", real time dropped " + (_session.DroppedMicroseconds / 1000).ToString(CultureInfo.InvariantCulture) + " ms"
            + ", searches " + _world.SearchBudget.Taken.ToString(CultureInfo.InvariantCulture) + "/" + _world.SearchBudget.PerTick.ToString(CultureInfo.InvariantCulture)
            + " this tick (" + _world.SearchBudget.TotalTaken.ToString(CultureInfo.InvariantCulture) + " taken, "
            + _world.SearchBudget.TotalRefused.ToString(CultureInfo.InvariantCulture) + " refused in all)";

        /// <summary>Raises (or lowers, when negative) the 4 corners of a cell (a cheat).</summary>
        [Command("sim.raise", "Raises the 4 corners of a cell by -1024..1024 (cheat)", MonoTargetType.Registry)]
        public string Raise(int cellX, int cellZ, int amount) =>
            Report(_sink.Submit(new DebugRaiseLandCommand(cellX, cellZ, amount), Origin),
                "raise cell " + cellX.ToString(CultureInfo.InvariantCulture) + ", " + cellZ.ToString(CultureInfo.InvariantCulture)
                + " by " + amount.ToString(CultureInfo.InvariantCulture));

        // Submitted is not applied: the handler may still refuse it (bad values, cheats off), which the match reports
        // as a command.rejected event.
        private string Report(bool submitted, string what)
        {
            string message = submitted ? what + ": submitted" : what + ": not submitted (unknown command or too large)";
            _log.Info(LogCategories.Simulation, "Console: " + message);
            return message;
        }
    }
}
