using System;
using Populous.Core.Identity;
using Populous.Input.Players;
using Populous.Simulation.Commands;
using Populous.Simulation.Commands.Orders;
using Populous.Simulation.Commands.Selection;
using Populous.Simulation.Orders;
using Populous.Simulation.Selection;

namespace Populous.Input.Orders
{
    /// <summary>
    /// Turns intents into commands for the local tribe (plan F6.5): the origin is always the local player's, and move
    /// orders carry <i>Stay Selected</i> from the player's settings (flipped by Alt for one order), read at each order so the
    /// options screen can switch it live. No allocation.
    /// </summary>
    public sealed class CommandIssuer
    {
        private readonly ICommandSink _sink;
        private readonly LocalPlayer _player;
        private readonly PlayerSettings _settings;

        public CommandIssuer(ICommandSink sink, LocalPlayer player, PlayerSettings settings)
        {
            _sink = sink ?? throw new ArgumentNullException(nameof(sink));
            _player = player ?? throw new ArgumentNullException(nameof(player));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        }

        /// <summary>The local player the commands are sent for.</summary>
        public LocalPlayer Player => _player;

        /// <summary>
        /// Submits the command of <paramref name="intent"/>. False when there is none for it (nothing, or an intent that
        /// needs a list: <see cref="IssueListed"/>) or the sink refused it.
        /// </summary>
        public bool Issue(in PlayerIntent intent)
        {
            CommandOrigin origin = _player.Origin;
            switch (intent.Kind)
            {
                case IntentKind.SelectUnit:
                    return _sink.Submit(new SelectUnitCommand(intent.Unit, intent.Mode), origin);
                case IntentKind.SelectArea:
                    return _sink.Submit(new SelectAreaCommand(intent.Point, intent.Diagonal, intent.Heading, intent.Mode), origin);
                case IntentKind.ClearSelection:
                    return _sink.Submit(new ClearSelectionCommand(), origin);
                case IntentKind.AssignGroup:
                    return _sink.Submit(new AssignGroupCommand(intent.Group), origin);
                case IntentKind.SelectGroup:
                    return _sink.Submit(new SelectGroupCommand(intent.Group, intent.Mode), origin);
                case IntentKind.FocusGroup:
                    // The camera is the caller's (presentation only); the group is selected as with the plain key.
                    return _sink.Submit(new SelectGroupCommand(intent.Group, SelectionMode.Replace), origin);
                case IntentKind.Move:
                    OrderFlags flags = FlagsOf(in intent);
                    return _sink.Submit(MoveCommand.ForSelection(intent.Point, flags), origin);
                case IntentKind.Build:
                    OrderFlags buildFlags = FlagsOf(in intent);
                    return _sink.Submit(BuildCommand.ForSelection(intent.Unit, buildFlags), origin);
                case IntentKind.Enter:
                    OrderFlags enterFlags = FlagsOf(in intent);
                    return _sink.Submit(EnterBuildingCommand.ForSelection(intent.Unit, enterFlags), origin);
                case IntentKind.Board:
                    OrderFlags boardFlags = FlagsOf(in intent);
                    return _sink.Submit(BoardCommand.ForSelection(intent.Unit, boardFlags), origin);
                case IntentKind.LeaveVehicle:
                    return _sink.Submit(new LeaveVehicleCommand(intent.Unit, true), origin);
                case IntentKind.Worship:
                    OrderFlags worshipFlags = FlagsOf(in intent);
                    return _sink.Submit(WorshipCommand.ForSelection(intent.Unit, worshipFlags), origin);
                case IntentKind.Attack:
                    OrderFlags attackFlags = FlagsOf(in intent);
                    return _sink.Submit(AttackCommand.ForSelection(intent.Unit, intent.Point, attackFlags), origin);
                case IntentKind.GatherWood:
                    OrderFlags woodFlags = FlagsOf(in intent);
                    return _sink.Submit(GatherWoodCommand.ForSelection(intent.Unit, woodFlags), origin);
                case IntentKind.Guard:
                    // Two or more guard posts (or Ctrl + Alt patrol points) chained make a patrol, as when placing them.
                    return _sink.Submit(GuardCommand.ForSelection(CellOf(intent.Point), FlagsOf(in intent)), origin);
                case IntentKind.SelectGuards:
                    return _sink.Submit(new SelectGuardsCommand(CellOf(intent.Point), true), origin);
                default:
                    return false;
            }
        }

        private static Populous.Core.Spatial.CellCoord CellOf(Populous.Core.Spatial.WorldCoord point) =>
            new Populous.Core.Spatial.CellCoord(point.UnitsX / Populous.Core.Spatial.MapMetrics.UnitsPerCell,
                point.UnitsZ / Populous.Core.Spatial.MapMetrics.UnitsPerCell);

        // The flags of an order intent. A chained order never deselects, whatever Stay Selected says (in the original: only
        // packets 0x57 … 0x5e, the unchained ones, do): the next click needs the selection. Built with ifs, not a chain of ?:
        // (IL2CPP spills across their branches, plan F18.1 P2).
        private OrderFlags FlagsOf(in PlayerIntent intent)
        {
            OrderFlags flags = _settings.KeepSelectionAfterOrder != intent.FlipKeepSelection ? OrderFlags.KeepSelection : OrderFlags.None;
            if (intent.Queue)
            {
                flags |= OrderFlags.Queue | OrderFlags.KeepSelection;
            }

            if (intent.Force)
            {
                flags |= OrderFlags.Force;
            }

            return flags;
        }

        /// <summary>Selects the first <paramref name="count"/> ids of <paramref name="units"/> (a double-click, D22; the history, D23).</summary>
        public bool IssueListed(SelectionMode mode, EntityId[] units, int count) =>
            count > 0 && _sink.Submit(new SelectUnitsCommand(mode, units, count), _player.Origin);
    }
}
