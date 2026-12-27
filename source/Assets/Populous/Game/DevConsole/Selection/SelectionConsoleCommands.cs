using System;
using System.Globalization;
using System.Text;
using Populous.Core.Diagnostics;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation;
using Populous.Simulation.Commands;
using Populous.Simulation.Commands.Orders;
using Populous.Simulation.Commands.Selection;
using Populous.Simulation.Orders;
using Populous.Simulation.Selection;
using QFSW.QC;
using ILog = Populous.Core.Diagnostics.ILog;

namespace Populous.DevConsole.Selection
{
    /// <summary>
    /// The selection's developer console commands (plan F6.8): reads go to the world's view; changes are the ordinary
    /// selection and order commands sent through the <see cref="ICommandSink"/> for <see cref="Tribe"/> with the console as
    /// the source, so they are checked, recorded and replayed like the player's own.
    /// </summary>
    public sealed class SelectionConsoleCommands
    {
        private readonly ICommandSink _sink;
        private readonly IWorldView _world;
        private readonly ILog _log;
        private TribeId _tribe;

        /// <summary>Commands for the match seen through <paramref name="world"/>, acting for <paramref name="tribe"/>.</summary>
        public SelectionConsoleCommands(ICommandSink sink, IWorldView world, TribeId tribe, ILog log)
        {
            _sink = sink ?? throw new ArgumentNullException(nameof(sink));
            _world = world ?? throw new ArgumentNullException(nameof(world));
            _log = log ?? throw new ArgumentNullException(nameof(log));
            Tribe = tribe;
        }

        /// <summary>The tribe the commands act for (the viewer's local tribe).</summary>
        public TribeId Tribe
        {
            get => _tribe;
            set => _tribe = value.IsNeutral ? TribeId.FromRaw(1) : value;
        }

        /// <summary>Origin of the commands: <see cref="Tribe"/>, from the console.</summary>
        public CommandOrigin Origin => new CommandOrigin(_tribe, CommandSource.DevConsole);

        /// <summary>The local tribe's selection and groups.</summary>
        [Command("selection.info", "Selected count and command groups of the local tribe", MonoTargetType.Registry)]
        public string Info() => Info(_tribe.Raw);

        /// <summary>A tribe's selection and groups.</summary>
        [Command("selection.info", "Selected count and command groups of a tribe (1-8)", MonoTargetType.Registry)]
        public string Info(int tribe)
        {
            if (tribe < 1 || tribe > TribeId.MaxTribes)
            {
                return "not a playable tribe: " + tribe.ToString(CultureInfo.InvariantCulture);
            }

            TribeId id = TribeId.FromRaw(tribe);
            ISelectionView selection = _world.Selection;
            var text = new StringBuilder();
            text.Append("tribe ").Append(tribe.ToString(CultureInfo.InvariantCulture)).Append(": ")
                .Append(selection.CountOf(id).ToString(CultureInfo.InvariantCulture)).Append(" selected");
            for (int group = 1; group <= selection.Rules.CommandGroups; group++)
            {
                int members = selection.CountInGroup(id, group);
                if (members > 0)
                {
                    text.Append(", group ").Append(group.ToString(CultureInfo.InvariantCulture)).Append(' ')
                        .Append(members.ToString(CultureInfo.InvariantCulture));
                }
            }

            return text.ToString();
        }

        /// <summary>Selects one unit (replacing the selection).</summary>
        [Command("selection.select", "Selects a unit of the local tribe (raw id), replacing the selection", MonoTargetType.Registry)]
        public string Select(ulong rawId) => Select(rawId, false);

        /// <summary>Selects one unit, adding it when <paramref name="add"/>.</summary>
        [Command("selection.select", "Selects a unit of the local tribe (raw id); true adds it to the selection", MonoTargetType.Registry)]
        public string Select(ulong rawId, bool add)
        {
            if (!EntityId.TryFromRaw(rawId, out EntityId unit) || unit.Kind != EntityKind.Unit)
            {
                return "not a unit id: " + rawId.ToString(CultureInfo.InvariantCulture);
            }

            return Report(_sink.Submit(new SelectUnitCommand(unit, add ? SelectionMode.Add : SelectionMode.Replace), Origin),
                (add ? "add " : "select ") + unit);
        }

        /// <summary>Deselects everything.</summary>
        [Command("selection.clear", "Deselects every unit of the local tribe", MonoTargetType.Registry)]
        public string Clear() => Report(_sink.Submit(new ClearSelectionCommand(), Origin), "clear");

        /// <summary>Selects a command group, or makes it from the selection.</summary>
        [Command("selection.group", "Selects command group g; true makes the group from the selection instead", MonoTargetType.Registry)]
        public string Group(int group, bool assign = false) =>
            assign
                ? Report(_sink.Submit(new AssignGroupCommand(group), Origin), "assign group " + group.ToString(CultureInfo.InvariantCulture))
                : Report(_sink.Submit(new SelectGroupCommand(group, SelectionMode.Replace), Origin),
                    "select group " + group.ToString(CultureInfo.InvariantCulture));

        /// <summary>The selection walks to the centre of a cell.</summary>
        [Command("selection.move", "The local tribe's selection walks to the centre of cell x, z; true keeps it selected", MonoTargetType.Registry)]
        public string Move(int cellX, int cellZ, bool keep = true)
        {
            MapMetrics metrics = _world.Map.Metrics;
            CellCoord cell = metrics.WrapCell(cellX, cellZ);
            WorldCoord destination = WorldCoord.FromUnits((cell.X * MapMetrics.UnitsPerCell) + (MapMetrics.UnitsPerCell / 2),
                (cell.Z * MapMetrics.UnitsPerCell) + (MapMetrics.UnitsPerCell / 2));
            return Report(_sink.Submit(MoveCommand.ForSelection(destination, keep ? OrderFlags.KeepSelection : OrderFlags.None), Origin),
                "move to cell " + cell.X.ToString(CultureInfo.InvariantCulture) + ", " + cell.Z.ToString(CultureInfo.InvariantCulture));
        }

        private string Report(bool submitted, string what)
        {
            string message = what + " (tribe " + _tribe.Raw.ToString(CultureInfo.InvariantCulture) + ")"
                + (submitted ? ": submitted" : ": not submitted");
            _log.Info(LogCategories.Simulation, "Console: " + message);
            return message;
        }
    }
}
