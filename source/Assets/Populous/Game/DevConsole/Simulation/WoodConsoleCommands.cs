using System;
using System.Globalization;
using Populous.Core.Identity;
using Populous.Simulation;
using Populous.Simulation.Commands;
using Populous.Simulation.Commands.Debug;
using Populous.Simulation.Entities;
using QFSW.QC;

namespace Populous.DevConsole.Simulation
{
    /// <summary>
    /// Wood in the developer console (plan F8.5): <c>selection.wood</c> (what the local selection carries),
    /// <c>debug.wood-sink</c> (a building becomes a consumer), <c>debug.fetch-wood</c> (the selection fetches for it),
    /// <c>wood.regrowths</c> (trees waiting to grow back).
    /// </summary>
    public sealed class WoodConsoleCommands
    {
        private readonly ICommandSink _sink;
        private readonly IWorldView _world;
        private readonly ConsoleTribe _local;

        /// <summary>Commands for the match seen through <paramref name="world"/>, acting for the tribe of <paramref name="local"/> (moves with the local seat).</summary>
        public WoodConsoleCommands(ICommandSink sink, IWorldView world, ConsoleTribe local)
        {
            _sink = sink ?? throw new ArgumentNullException(nameof(sink));
            _world = world ?? throw new ArgumentNullException(nameof(world));
            _local = local ?? throw new ArgumentNullException(nameof(local));
        }

        private TribeId Tribe => _local.Tribe;

        private CommandOrigin Origin => new CommandOrigin(_local.Tribe, CommandSource.Human);

        /// <summary>Units of wood the local selection carries, and by how many people.</summary>
        [Command("selection.wood", "Wood carried by the local selection", MonoTargetType.Registry)]
        public string SelectionWood()
        {
            EntityPoolView<UnitData> units = _world.Entities.Units;
            int carriers = 0;
            int wood = 0;
            int selected = 0;
            foreach (int slot in units.Slots)
            {
                ref readonly UnitData unit = ref units.Read(slot);
                if (!unit.Selected || unit.Owner != Tribe)
                {
                    continue;
                }

                selected++;
                if (unit.CarriedWood > 0)
                {
                    carriers++;
                    wood += unit.CarriedWood;
                }
            }

            return selected.ToString(CultureInfo.InvariantCulture) + " selected, " + carriers.ToString(CultureInfo.InvariantCulture)
                + " carrying " + wood.ToString(CultureInfo.InvariantCulture) + " units";
        }

        /// <summary>The building in slot n wants that many units of wood (0 removes it).</summary>
        [Command("debug.wood-sink", "Building in slot n wants units of wood for the local tribe (0 removes it; cheat)", MonoTargetType.Registry)]
        public string WoodSink(int buildingSlot, int units)
        {
            if (!TryBuilding(buildingSlot, out EntityId id))
            {
                return "no building in slot " + buildingSlot.ToString(CultureInfo.InvariantCulture);
            }

            bool submitted = _sink.Submit(new DebugWoodSinkCommand(id, units), Origin);
            return "sink " + id + " wants " + units.ToString(CultureInfo.InvariantCulture) + (submitted ? ": submitted" : ": not submitted");
        }

        /// <summary>The local selection fetches wood for the building in slot n (the builders' loop).</summary>
        [Command("debug.fetch-wood", "The local selection fetches wood for the sink building in slot n (cheat)", MonoTargetType.Registry)]
        public string FetchWood(int buildingSlot)
        {
            if (!TryBuilding(buildingSlot, out EntityId id))
            {
                return "no building in slot " + buildingSlot.ToString(CultureInfo.InvariantCulture);
            }

            bool submitted = _sink.Submit(new DebugFetchWoodCommand(id), Origin);
            return "fetch for " + id + (submitted ? ": submitted" : ": not submitted");
        }

        /// <summary>Trees waiting to grow back: cell and turns left.</summary>
        [Command("wood.regrowths", "Trees waiting to grow back", MonoTargetType.Registry)]
        public string Regrowths()
        {
            Populous.Simulation.Resources.ITreeRegrowthsView regrowths = _world.TreeRegrowths;
            var text = new System.Text.StringBuilder();
            text.Append(regrowths.Count).Append(" waiting");
            for (int i = 0; i < regrowths.Count && i < 16; i++)
            {
                text.Append('\n').Append("  cell ").Append(regrowths.CellAt(i)).Append(": ").Append(regrowths.TurnsLeftAt(i)).Append(" turns");
            }

            return text.ToString();
        }

        private bool TryBuilding(int slot, out EntityId id)
        {
            EntityPoolView<BuildingData> buildings = _world.Entities.Buildings;
            id = EntityId.None;
            if (slot < 0 || slot >= buildings.HighWater || !buildings.IsAliveSlot(slot))
            {
                return false;
            }

            id = buildings.IdAt(slot);
            return true;
        }
    }
}
