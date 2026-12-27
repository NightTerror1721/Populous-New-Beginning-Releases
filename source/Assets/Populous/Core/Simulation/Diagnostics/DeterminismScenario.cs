using System;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Simulation.Commands;
using Populous.Simulation.Commands.Debug;
using Populous.Simulation.Commands.Selection;
using Populous.Simulation.Commands.Session;
using Populous.Simulation.Selection;

namespace Populous.Simulation.Diagnostics
{
    /// <summary>
    /// A seeded command driver for determinism tests and the headless player run (plan F4.6): raises and lowers land at
    /// random cells, for random tribes and sources, now and then changes the game speed, and selects with random
    /// boxes or clears the selection (F6). What it submits for a tick
    /// depends only on (scenario seed, tick), never on earlier calls, so a driver that skips ticks (a frame running
    /// several) still submits the same commands at the same ticks. Its numbers come from its own mixer, never from the
    /// world's random stream.
    /// </summary>
    public sealed class DeterminismScenario
    {
        private readonly ulong _seed;
        private readonly int _commandsPerSecond;
        private readonly int _ticksPerSecond;

        /// <summary>A scenario of about <paramref name="commandsPerSecond"/> commands per second of game time.</summary>
        public DeterminismScenario(ulong scenarioSeed, int commandsPerSecond, int ticksPerSecond = 48)
        {
            if (commandsPerSecond < 0 || commandsPerSecond > ticksPerSecond)
            {
                throw new ArgumentOutOfRangeException(nameof(commandsPerSecond), commandsPerSecond, "0 … one per tick");
            }

            if (ticksPerSecond < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(ticksPerSecond), ticksPerSecond, "at least 1");
            }

            _seed = scenarioSeed;
            _commandsPerSecond = commandsPerSecond;
            _ticksPerSecond = ticksPerSecond;
        }

        /// <summary>Submits this tick's commands (none on most ticks) for <paramref name="tick"/>; returns how many.</summary>
        public int SubmitFor(long tick, CommandSink sink, in MapMetrics metrics)
        {
            if (sink == null)
            {
                throw new ArgumentNullException(nameof(sink));
            }

            ulong roll = Mix(_seed ^ Mix(unchecked((ulong)tick)));
            if ((int)(roll % (ulong)_ticksPerSecond) >= _commandsPerSecond)
            {
                return 0;
            }

            ulong a = Mix(roll);
            CommandSource source = (a >> 8) % 2 == 0 ? CommandSource.Human : CommandSource.Computer;
            var origin = new CommandOrigin(TribeId.FromRaw(1 + (int)(a % TribeId.MaxTribes)), source);
            if ((a >> 16) % 16 == 0)
            {
                return sink.SubmitAt(new SetGameSpeedCommand(1 + (int)((a >> 24) % 5)), origin, tick) ? 1 : 0;
            }

            ulong kind = (a >> 16) % 16;
            if (kind <= 3)
            {
                // F6: selection boxes and clears, so the selection state takes part in every determinism run.
                if (kind == 3)
                {
                    return sink.SubmitAt(new ClearSelectionCommand(), origin, tick) ? 1 : 0;
                }

                ulong box = Mix(a ^ 0x5E1EC7UL);
                var corner = WorldCoord.FromRaw((int)(box % (ulong)metrics.WorldRawSize), (int)((box >> 32) % (ulong)metrics.WorldRawSize));
                ulong size = Mix(box);
                const int span = 2 * 12 * MapMetrics.UnitsPerCell * WorldCoord.SubUnitsPerUnit;
                var diagonal = WorldOffset.FromRaw((int)(size % span) - (span / 2), (int)((size >> 24) % span) - (span / 2));
                var heading = Angle.FromSteps((int)((size >> 48) & Angle.StepMask));
                var mode = kind == 1 ? SelectionMode.Add : SelectionMode.Replace;
                return sink.SubmitAt(new SelectAreaCommand(corner, diagonal, heading, mode), origin, tick) ? 1 : 0;
            }

            ulong b = Mix(a);
            int x = (int)(b % (ulong)metrics.CellsPerSide);
            int z = (int)((b >> 20) % (ulong)metrics.CellsPerSide);
            int amount = 16 + (int)((b >> 40) % 113);
            if (((b >> 60) & 1) != 0)
            {
                amount = -amount;
            }

            return sink.SubmitAt(new DebugRaiseLandCommand(x, z, amount), origin, tick) ? 1 : 0;
        }

        // SplitMix64's finaliser: a good 64-bit mixer, exact on every platform.
        private static ulong Mix(ulong value)
        {
            unchecked
            {
                value += 0x9E3779B97F4A7C15UL;
                value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
                value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
                return value ^ (value >> 31);
            }
        }
    }
}
