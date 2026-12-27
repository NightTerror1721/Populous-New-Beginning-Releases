using System;
using System.Globalization;
using Populous.Core.Identity;
using Populous.Simulation;
using Populous.Simulation.Commands;
using Populous.Simulation.Commands.Debug;
using Populous.Simulation.Visibility;
using QFSW.QC;

namespace Populous.DevConsole.Simulation
{
    /// <summary>
    /// The fog of war in the developer console (plan F13.12 A.8): <c>fog.reveal-all</c>, <c>fog.hide-all</c>, <c>fog.reveal</c>
    /// (cheats, through <c>debug.fog</c>) and <c>fog.show</c> (read only). Tribe 0 = every tribe.
    /// </summary>
    public sealed class FogConsoleCommands
    {
        private readonly ICommandSink _sink;
        private readonly IWorldView _world;
        private readonly ConsoleTribe _local;

        /// <summary>Commands for the match seen through <paramref name="world"/>, sent as the tribe of <paramref name="local"/>.</summary>
        public FogConsoleCommands(ICommandSink sink, IWorldView world, ConsoleTribe local)
        {
            _sink = sink ?? throw new ArgumentNullException(nameof(sink));
            _world = world ?? throw new ArgumentNullException(nameof(world));
            _local = local ?? throw new ArgumentNullException(nameof(local));
        }

        private CommandOrigin Origin => new CommandOrigin(_local.Tribe, CommandSource.Human);

        /// <summary>The whole map seen for good by a tribe (0 = all).</summary>
        [Command("fog.reveal-all", "Tribe t (0 = all) sees the whole map for good (cheat)", MonoTargetType.Registry)]
        public string RevealAll(int tribe = 0) => Send(DebugFogCommand.RevealAll, tribe, 0, 0, 0);

        /// <summary>A tribe forgets what it explored and revealed (0 = all).</summary>
        [Command("fog.hide-all", "Tribe t (0 = all) forgets what it explored (cheat)", MonoTargetType.Registry)]
        public string HideAll(int tribe = 0) => Send(DebugFogCommand.HideAll, tribe, 0, 0, 0);

        /// <summary>A disc seen for good by a tribe (0 = all), as the original's Reveal Fog Area.</summary>
        [Command("fog.reveal", "Tribe t (0 = all) sees a disc of r cells round cell x z for good (cheat)", MonoTargetType.Registry)]
        public string Reveal(int tribe, int x, int z, int radius = 5) => Send(DebugFogCommand.Reveal, tribe, x, z, radius);

        /// <summary>The fog rules and what each tribe has explored and sees now.</summary>
        [Command("fog.show", "Shows the fog of war rules and each tribe's explored and seen cells", MonoTargetType.Registry)]
        public string Show()
        {
            IVisibilityView layer = _world.Visibility;
            if (!layer.Enabled)
            {
                return "no fog of war in this match";
            }

            var explored = new int[TribeId.MaxTribes];
            var seen = new int[TribeId.MaxTribes];
            int cells = layer.Metrics.CellCount;
            for (int i = 0; i < cells; i++)
            {
                byte e = layer.ExploredMask(i);
                byte s = layer.SeenMask(i);
                for (int t = 0; t < TribeId.MaxTribes; t++)
                {
                    explored[t] += (e >> t) & 1;
                    seen[t] += (s >> t) & 1;
                }
            }

            var text = new System.Text.StringBuilder();
            text.Append("exploration ").Append(layer.ExplorationOn ? "on" : "off").Append(", line of sight ")
                .Append(layer.LineOfSightOn ? "on" : "off").Append('\n');
            for (int t = 0; t < TribeId.MaxTribes; t++)
            {
                text.Append("tribe ").Append((t + 1).ToString(CultureInfo.InvariantCulture)).Append(": explored ")
                    .Append(Percent(explored[t], cells)).Append(", seen ").Append(Percent(seen[t], cells)).Append('\n');
            }

            return text.ToString();
        }

        private static string Percent(int count, int of) => (count * 100L / of).ToString(CultureInfo.InvariantCulture) + " %";

        private string Send(int action, int tribe, int x, int z, int radius)
        {
            if (tribe < 0 || tribe > TribeId.MaxTribes)
            {
                return "tribe must be 0 (all) … " + TribeId.MaxTribes.ToString(CultureInfo.InvariantCulture);
            }

            TribeId id = tribe == 0 ? TribeId.Neutral : TribeId.FromRaw(tribe);
            bool submitted = _sink.Submit(new DebugFogCommand(action, id, x, z, radius), Origin);
            return submitted ? "submitted" : "not submitted";
        }
    }
}
