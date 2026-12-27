using System;
using System.Globalization;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation;
using Populous.Simulation.Buildings;
using Populous.Simulation.Commands;
using Populous.Simulation.Commands.Orders;
using Populous.Simulation.Entities;
using Populous.Simulation.Orders;
using QFSW.QC;

namespace Populous.DevConsole.Buildings
{
    /// <summary>
    /// Plans in the developer console (plan F9.6): <c>build.place</c> and <c>build.cancel</c> send the player's commands;
    /// <c>build.check</c> asks the placement rules and says whether the building fits and why not (read only).
    /// </summary>
    public sealed class BuildingConsoleCommands
    {
        private readonly ICommandSink _sink;
        private readonly IWorldView _world;
        private readonly ConsoleTribe _local;

        /// <summary>Commands for the match seen through <paramref name="world"/>, acting for the tribe of <paramref name="local"/> (moves with the local seat).</summary>
        public BuildingConsoleCommands(ICommandSink sink, IWorldView world, ConsoleTribe local)
        {
            _sink = sink ?? throw new ArgumentNullException(nameof(sink));
            _world = world ?? throw new ArgumentNullException(nameof(world));
            _local = local ?? throw new ArgumentNullException(nameof(local));
        }

        private TribeId Tribe => _local.Tribe;

        private CommandOrigin Origin => new CommandOrigin(_local.Tribe, CommandSource.Human);

        /// <summary>Places a plan of a building on cell x z, turned q quarters.</summary>
        [Command("build.place", "Places a plan of the building on cell x z (q quarter turns) for the local tribe", MonoTargetType.Registry)]
        public string Place(string building, int x, int z, int quarter = 0)
        {
            if (!_world.Definitions.TryFindBuilding(building, out DefinitionIndex index))
            {
                return "no building \"" + building + "\"";
            }

            bool submitted = _sink.Submit(new PlacePlanCommand(index, new CellCoord(x, z), quarter & 3), Origin);
            return submitted ? "submitted (" + Check(building, x, z, quarter) + ")" : "not submitted";
        }

        /// <summary>Adds damage points to the building in slot n (plan F9.11, cheat).</summary>
        [Command("build.damage", "Adds damage points to the building in slot n (cheat)", MonoTargetType.Registry)]
        public string Damage(int slot, int points) => SubmitTo(slot, id => _sink.Submit(new Populous.Simulation.Commands.Debug.DebugDamageBuildingCommand(id, points), Origin));

        /// <summary>Toggles the dismantle mode of the local tribe's building in slot n, as its popup house does.</summary>
        [Command("build.dismantle", "Toggles the dismantle mode of the local tribe's building in slot n (its braves take it apart)",
            MonoTargetType.Registry)]
        public string Dismantle(int slot) => SubmitTo(slot, id => _sink.Submit(new DismantleCommand(id, !_world.Entities.Buildings.Read(slot).DismantleMode), Origin));

        private string SubmitTo(int slot, Func<EntityId, bool> submit)
        {
            if (slot < 0 || slot >= _world.Entities.Buildings.HighWater || !_world.Entities.Buildings.IsAliveSlot(slot))
            {
                return "no building in slot " + slot.ToString(CultureInfo.InvariantCulture);
            }

            return submit(_world.Entities.Buildings.IdAt(slot)) ? "submitted" : "not submitted";
        }

        /// <summary>The local tribe's selection guards cell x z (plan F9.14); queue appends (two or more posts: a patrol).</summary>
        [Command("guard.place", "The selection guards cell x z (queue = 1 appends: chained posts make a patrol)", MonoTargetType.Registry)]
        public string GuardPlace(int x, int z, int queue = 0)
        {
            var cell = new CellCoord(x, z);
            if (!_world.Placement.IsFreeForPost(cell))
            {
                return "no guard post there (water, a building or blocking scenery)";
            }

            OrderFlags flags = OrderFlags.KeepSelection | (queue != 0 ? OrderFlags.Queue : OrderFlags.None);
            return _sink.Submit(GuardCommand.ForSelection(cell, flags), Origin) ? "submitted" : "not submitted";
        }

        /// <summary>Removes the own plan in building slot n.</summary>
        [Command("build.cancel", "Removes the local tribe's plan in building slot n", MonoTargetType.Registry)]
        public string Cancel(int slot)
        {
            if (slot < 0 || slot >= _world.Entities.Buildings.HighWater || !_world.Entities.Buildings.IsAliveSlot(slot))
            {
                return "no building in slot " + slot.ToString(CultureInfo.InvariantCulture);
            }

            bool submitted = _sink.Submit(new CancelPlanCommand(_world.Entities.Buildings.IdAt(slot)), Origin);
            return submitted ? "submitted" : "not submitted";
        }

        /// <summary>Whether a building fits on cell x z and, when not, the first reason and cell.</summary>
        [Command("build.check", "Says whether the building fits on cell x z (q quarter turns) and why not", MonoTargetType.Registry)]
        public string Check(string building, int x, int z, int quarter = 0)
        {
            if (!_world.Definitions.TryFindBuilding(building, out DefinitionIndex index))
            {
                return "no building \"" + building + "\"";
            }

            PlacementResult result = _world.Placement.Check(new PlacementQuery(index, Tribe, new CellCoord(x, z), quarter));
            return result.Ok ? "fits" : "no: " + result.Reason + " at " + result.FirstBadCell;
        }
    }
}
