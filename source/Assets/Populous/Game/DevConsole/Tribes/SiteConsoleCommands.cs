using System;
using System.Globalization;
using System.Text;
using Populous.Core.Identity;
using Populous.Simulation;
using Populous.Simulation.Commands;
using Populous.Simulation.Commands.Debug;
using Populous.Simulation.Tribes;
using QFSW.QC;

namespace Populous.DevConsole.Tribes
{
    /// <summary>
    /// Reincarnation sites in the developer console (plan F9.15): <c>site.create</c>, <c>site.relocate</c>,
    /// <c>site.remove</c> (cheats, through <c>debug.site</c>) and <c>site.show</c> (read only).
    /// </summary>
    public sealed class SiteConsoleCommands
    {
        private readonly ICommandSink _sink;
        private readonly IWorldView _world;
        private readonly ConsoleTribe _local;

        /// <summary>Commands for the match seen through <paramref name="world"/>, sent as the tribe of <paramref name="local"/> (moves with the local seat).</summary>
        public SiteConsoleCommands(ICommandSink sink, IWorldView world, ConsoleTribe local)
        {
            _sink = sink ?? throw new ArgumentNullException(nameof(sink));
            _world = world ?? throw new ArgumentNullException(nameof(world));
            _local = local ?? throw new ArgumentNullException(nameof(local));
        }

        private CommandOrigin Origin => new CommandOrigin(_local.Tribe, CommandSource.Human);

        /// <summary>A new site for a tribe without one, at a cell (height: the ground there).</summary>
        [Command("site.create", "Creates tribe t's reincarnation site at cell x z (cheat)", MonoTargetType.Registry)]
        public string Create(int tribe, int x, int z) => Send(DebugSiteCommand.Create, tribe, x, z, -1);

        /// <summary>Moves a tribe's site at once (height: the moved-site rule, or the given one).</summary>
        [Command("site.relocate", "Moves tribe t's reincarnation site to cell x z at once (cheat)", MonoTargetType.Registry)]
        public string Relocate(int tribe, int x, int z, int height = -1) => Send(DebugSiteCommand.Relocate, tribe, x, z, height);

        /// <summary>Removes a tribe's site.</summary>
        [Command("site.remove", "Removes tribe t's reincarnation site (cheat)", MonoTargetType.Registry)]
        public string Remove(int tribe) => Send(DebugSiteCommand.Remove, tribe, 0, 0, -1);

        /// <summary>Switches a tribe's reincarnation off (no soul, site unmarked).</summary>
        [Command("site.off", "Switches tribe t's reincarnation off (cheat)", MonoTargetType.Registry)]
        public string Off(int tribe) => Send(DebugSiteCommand.SwitchOff, tribe, 0, 0, -1);

        /// <summary>Switches a tribe's reincarnation on again (the area is marked again when the site moves).</summary>
        [Command("site.on", "Switches tribe t's reincarnation on (cheat)", MonoTargetType.Registry)]
        public string On(int tribe) => Send(DebugSiteCommand.SwitchOn, tribe, 0, 0, -1);

        /// <summary>Every site: tribe, centre, height, whether it is still being prepared.</summary>
        [Command("site.show", "Lists the reincarnation sites", MonoTargetType.Registry)]
        public string Show()
        {
            var text = new StringBuilder();
            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                ref readonly ReincarnationSite site = ref _world.Sites[TribeId.FromRaw(raw)];
                if (!site.Active)
                {
                    continue;
                }

                text.Append("tribe ").Append(raw.ToString(CultureInfo.InvariantCulture)).Append(": ").Append(site.Centre.ToString())
                    .Append(" height ").Append(site.Height.ToString(CultureInfo.InvariantCulture))
                    .Append(site.Preparing ? " (preparing)" : string.Empty)
                    .Append(_world.Sites.IsEnabled(TribeId.FromRaw(raw)) ? string.Empty : " (reincarnation off)").Append('\n');
            }

            return text.Length == 0 ? "no sites" : text.ToString();
        }

        private string Send(int action, int tribe, int x, int z, int height)
        {
            if (tribe < 1 || tribe > TribeId.MaxTribes)
            {
                return "tribe must be 1 … " + TribeId.MaxTribes.ToString(CultureInfo.InvariantCulture);
            }

            bool submitted = _sink.Submit(new DebugSiteCommand(action, TribeId.FromRaw(tribe), x, z, height), Origin);
            return submitted ? "submitted" : "not submitted";
        }
    }
}
