using System;
using System.Globalization;
using System.Text;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation;
using Populous.Simulation.Commands;
using Populous.Simulation.Buildings;
using Populous.Simulation.Effects;
using Populous.Simulation.Entities;
using Populous.Simulation.Spells;
using QFSW.QC;

namespace Populous.DevConsole.Simulation
{
    /// <summary>
    /// Spells in the developer console (plan F10.9–F10.10): <c>spell.cast</c> (the local tribe's shaman casts at cell x z),
    /// <c>spell.sky</c> (cheat: from the sky, free), <c>spell.grant</c>, <c>spell.grant-all</c>, <c>spell.fill</c>, <c>spell.bonus</c>,
    /// <c>spell.revoke</c>, <c>spell.revoke-all</c> (cheats), <c>building.grant</c> / <c>revoke</c> / <c>grant-all</c> / <c>revoke-all</c> (cheats),
    /// <c>building.show</c>,
    /// <c>spell.toggle</c> (charging on/off), <c>tribe.training</c> (training mana on/off), <c>spy.disguise</c> (the selected spies' disguise),
    /// <c>order.scatter</c> (the selection scatters), <c>vehicle.board</c> / <c>vehicle.leave</c> (F12.1.3), <c>tribe.vehicle-use</c> (F12.1.4), <c>order.call-to-arms</c> (the local tribe's drum towers call to arms),
    /// <c>spell.show</c> (charges, progress, mode), <c>effect.remove-own</c> and <c>shaman.move-site</c>.
    /// </summary>
    public sealed class SpellConsoleCommands
    {
        private readonly ICommandSink _sink;
        private readonly IWorldView _world;
        private readonly ConsoleTribe _local;

        /// <summary>Commands for the match seen through <paramref name="world"/>, acting for the tribe of <paramref name="local"/> (moves with the local seat).</summary>
        public SpellConsoleCommands(ICommandSink sink, IWorldView world, ConsoleTribe local)
        {
            _sink = sink ?? throw new ArgumentNullException(nameof(sink));
            _world = world ?? throw new ArgumentNullException(nameof(world));
            _local = local ?? throw new ArgumentNullException(nameof(local));
        }

        private TribeId Tribe => _local.Tribe;

        private CommandOrigin Origin => new CommandOrigin(_local.Tribe, CommandSource.Human);

        /// <summary>The local tribe's shaman casts a spell at cell x z.</summary>
        [Command("spell.cast", "The local tribe's shaman casts the spell at cell x z", MonoTargetType.Registry)]
        public string Cast(string spell, int x, int z) => Submit(spell, s => new CastSpellCommand(s, Cell(x, z)));

        /// <summary>Casts a spell at cell x z from the sky, free (cheat).</summary>
        [Command("spell.sky", "Casts the spell at cell x z from the sky, free (cheat)", MonoTargetType.Registry)]
        public string Sky(string spell, int x, int z) => Submit(spell, s => new CastSpellCommand(s, Cell(x, z), default, CastFlags.FromSky | CastFlags.Free));

        /// <summary>Makes a spell available to the local tribe (cheat).</summary>
        [Command("spell.grant", "Makes the spell available to the local tribe (cheat)", MonoTargetType.Registry)]
        public string Grant(string spell) => Submit(spell, s => new DebugSpellCommand(DebugSpellAction.Grant, s, 0));

        /// <summary>Fills every available spell of the local tribe (cheat).</summary>
        [Command("spell.fill", "Fills every available spell of the local tribe (cheat)", MonoTargetType.Registry)]
        public string Fill() => _sink.Submit(new DebugSpellCommand(DebugSpellAction.Fill, 0, 0), Origin) ? "submitted" : "not submitted";

        /// <summary>
        /// Every spell for the local tribe with full charges and a full mana pool (cheat); <c>infinite</c> also turns the
        /// infinite-spells cheat on (nothing is paid), <c>off</c> turns it off.
        /// </summary>
        [Command("spell.grant-all", "Every spell, full charges and mana for the local tribe (cheat); 'infinite' = unlimited until 'off'", MonoTargetType.Registry)]
        public string GrantAll(string mode = "")
        {
            GrantAllSpellsMode value;
            switch ((mode ?? string.Empty).Trim().ToLowerInvariant())
            {
                case "":
                    value = GrantAllSpellsMode.Grant;
                    break;
                case "infinite":
                    value = GrantAllSpellsMode.Infinite;
                    break;
                case "off":
                    value = GrantAllSpellsMode.Off;
                    break;
                default:
                    return "mode must be empty, infinite or off";
            }

            return _sink.Submit(new GrantAllSpellsCommand(value), Origin) ? "submitted" : "not submitted";
        }

        /// <summary>
        /// Switches the charging of a spell of the local tribe, as a right click on its button: <c>one</c> toggles this spell,
        /// <c>all</c> sets every available spell to the opposite of this one, <c>only</c> charges only this one (again: back).
        /// </summary>
        [Command("spell.toggle", "Switches a spell's charging on/off: scope one (default), all, or only (charge only this one; again = back)", MonoTargetType.Registry)]
        public string Toggle(string spell, string scope = "one")
        {
            SpellChargingScope value;
            switch ((scope ?? string.Empty).Trim().ToLowerInvariant())
            {
                case "":
                case "one":
                    value = SpellChargingScope.One;
                    break;
                case "all":
                    value = SpellChargingScope.All;
                    break;
                case "only":
                    value = SpellChargingScope.Only;
                    break;
                default:
                    return "scope must be one, all or only";
            }

            return Submit(spell, s => new SetSpellChargingCommand(s, value, _world.Spells.State(Tribe, s).Paused));
        }

        /// <summary>Switches the local tribe's training mana on or off (plan F11.6).</summary>
        [Command("tribe.training", "Switches the local tribe's training mana on (true) or off (false)", MonoTargetType.Registry)]
        public string Training(bool on) =>
            _sink.Submit(new Populous.Simulation.Buildings.SetTrainingCommand(on), Origin) ? "training " + (on ? "on" : "off") : "not submitted";

        /// <summary>The selected spies disguise as a tribe (plan F11.10; the local tribe takes the disguise off).</summary>
        [Command("spy.disguise", "The selected spies disguise as tribe n (1-8); the local tribe's number shows their own again", MonoTargetType.Registry)]
        public string Disguise(int tribe) =>
            tribe < 1 || tribe > Populous.Core.Identity.TribeId.MaxTribes ? "tribe must be 1-" + Populous.Core.Identity.TribeId.MaxTribes
            : _sink.Submit(Populous.Simulation.Commands.Orders.DisguiseCommand.ForSelection(Populous.Core.Identity.TribeId.FromRaw(tribe)), Origin)
                ? "disguised as tribe " + tribe : "not submitted";

        /// <summary>The selection scatters (plan F11.11, PA 126).</summary>
        [Command("order.scatter", "The selected people scatter, then take their orders up again", MonoTargetType.Registry)]
        public string Scatter() =>
            _sink.Submit(Populous.Simulation.Commands.Orders.ScatterCommand.ForSelection(), Origin) ? "scatter" : "not submitted";

        /// <summary>The local tribe's warrior-held drum towers call to arms (plan F11.11, PA 124).</summary>
        [Command("order.call-to-arms", "The local tribe's drum towers held by a warrior send the people near them to attack", MonoTargetType.Registry)]
        public string CallToArms() =>
            _sink.Submit(new Populous.Simulation.Commands.Orders.CallToArmsCommand(), Origin) ? "call to arms" : "not submitted";

        /// <summary>The selection gets on the vehicle in slot n (plan F12.1.3).</summary>
        [Command("vehicle.board", "The selected people get on the vehicle in slot n", MonoTargetType.Registry)]
        public string Board(int slot) =>
            !VehicleAt(slot, out EntityId vehicle) ? "no vehicle in slot " + slot
            : _sink.Submit(Populous.Simulation.Commands.Orders.BoardCommand.ForSelection(vehicle, Populous.Simulation.Orders.OrderFlags.None), Origin)
                ? "board " + slot : "not submitted";

        /// <summary>The riders of the vehicle in slot n get off: everyone (the popup's button) or the driver alone (plan F12.1.3).</summary>
        [Command("vehicle.leave", "The riders of the vehicle in slot n get off: all = everyone, else the driver", MonoTargetType.Registry)]
        public string Leave(int slot, bool all = true) =>
            !VehicleAt(slot, out EntityId vehicle) ? "no vehicle in slot " + slot
            : _sink.Submit(new Populous.Simulation.Commands.Orders.LeaveVehicleCommand(vehicle, all), Origin) ? "leave " + slot : "not submitted";

        /// <summary>How the local tribe's people take vehicles by themselves (plan F12.1.4).</summary>
        [Command("tribe.vehicle-use", "How the local tribe's people take vehicles by themselves: never, original, smart or default", MonoTargetType.Registry)]
        public string VehicleUse(string mode)
        {
            Populous.Data.Definitions.VehicleUse? use;
            switch (mode)
            {
                case "never": use = Populous.Data.Definitions.VehicleUse.Never; break;
                case "original": use = Populous.Data.Definitions.VehicleUse.Original; break;
                case "smart": use = Populous.Data.Definitions.VehicleUse.Smart; break;
                case "default": use = null; break;
                default: return "mode must be never, original, smart or default";
            }

            return _sink.Submit(new Populous.Simulation.Vehicles.SetVehicleUseCommand(use), Origin) ? "vehicle use " + mode : "not submitted";
        }

        private bool VehicleAt(int slot, out EntityId vehicle)
        {
            bool alive = slot >= 0 && slot < _world.Entities.Vehicles.HighWater && _world.Entities.Vehicles.IsAliveSlot(slot);
            vehicle = alive ? _world.Entities.Vehicles.IdAt(slot) : EntityId.None;
            return alive;
        }

        /// <summary>Takes a spell away from the local tribe (cheat).</summary>
        [Command("spell.revoke", "Takes the spell away from the local tribe: not available, no charges (cheat)", MonoTargetType.Registry)]
        public string Revoke(string spell) => Submit(spell, s => new DebugSpellCommand(DebugSpellAction.Revoke, s, 0));

        /// <summary>Takes every spell away from the local tribe (cheat).</summary>
        [Command("spell.revoke-all", "Takes every spell away from the local tribe (cheat)", MonoTargetType.Registry)]
        public string RevokeAll() => _sink.Submit(new DebugSpellCommand(DebugSpellAction.RevokeAll, 0, 0), Origin) ? "submitted" : "not submitted";

        /// <summary>Makes a building available to the local tribe for good (cheat).</summary>
        [Command("building.grant", "Makes the building available to the local tribe for good (cheat)", MonoTargetType.Registry)]
        public string GrantBuilding(string building) => SubmitBuilding(building, DebugBuildingAction.Grant);

        /// <summary>Takes a building away from the local tribe (cheat).</summary>
        [Command("building.revoke", "Takes the building away from the local tribe: not available, no uses left (cheat)", MonoTargetType.Registry)]
        public string RevokeBuilding(string building) => SubmitBuilding(building, DebugBuildingAction.Revoke);

        /// <summary>Makes every building the local tribe can place available for good (cheat).</summary>
        [Command("building.grant-all", "Makes every placeable building available to the local tribe for good (cheat)", MonoTargetType.Registry)]
        public string GrantAllBuildings() =>
            _sink.Submit(new DebugBuildingCommand(DebugBuildingAction.GrantAll, 0), Origin) ? "submitted" : "not submitted";

        /// <summary>Takes every building away from the local tribe (cheat).</summary>
        [Command("building.revoke-all", "Takes every building away from the local tribe (cheat)", MonoTargetType.Registry)]
        public string RevokeAllBuildings() =>
            _sink.Submit(new DebugBuildingCommand(DebugBuildingAction.RevokeAll, 0), Origin) ? "submitted" : "not submitted";

        /// <summary>The local tribe's buildings: available for good, uses left, or not.</summary>
        [Command("building.show", "The local tribe's buildings: available for good, uses left, or not available", MonoTargetType.Registry)]
        public string ShowBuildings()
        {
            var text = new StringBuilder();
            var definitions = _world.Definitions;
            for (int b = 0; b < definitions.BuildingCount; b++)
            {
                DefinitionIndex building = DefinitionIndex.FromInt(b);
                if (definitions.Building(building).Has(Populous.Data.Definitions.BuildingRoles.LevelOnly))
                {
                    continue;
                }

                int uses = _world.Tribes.UsesOf(Tribe, building);
                text.Append(text.Length > 0 ? "\n" : string.Empty).Append(definitions.Building(building).Id).Append(": ")
                    .Append(_world.Tribes.IsPermanent(Tribe, building) ? "available" : uses > 0 ? uses + " uses" : "not available");
            }

            return text.ToString();
        }

        private string SubmitBuilding(string id, DebugBuildingAction action) =>
            !_world.Definitions.TryFindBuilding(id, out DefinitionIndex building) ? "no building \"" + id + "\""
            : _sink.Submit(new DebugBuildingCommand(action, building.Value), Origin) ? "submitted" : "not submitted";

        /// <summary>Gives bonus charges of a spell (cheat).</summary>
        [Command("spell.bonus", "Gives bonus charges of the spell to the local tribe (cheat)", MonoTargetType.Registry)]
        public string Bonus(string spell, int count = 1) => Submit(spell, s => new DebugSpellCommand(DebugSpellAction.Bonus, s, count));

        /// <summary>The local tribe's spells.</summary>
        [Command("spell.show", "The local tribe's spells: availability, charges, bonus, progress", MonoTargetType.Registry)]
        public string Show()
        {
            var text = new StringBuilder();
            text.Append("pool ").Append(_world.Tribes[Tribe].Mana.ToString(CultureInfo.InvariantCulture))
                .Append(_world.Spells.IsInfinite(Tribe) ? ", infinite" : string.Empty);
            var spells = _world.Definitions.Source.Spells;
            for (int s = 0; s < spells.Count; s++)
            {
                TribeSpellState state = _world.Spells.State(Tribe, s);
                if (state.Availability == SpellAvailability.None && state.BonusCharges == 0)
                {
                    continue;
                }

                text.Append('\n').Append(spells[s].Id).Append(": ").Append(state.Availability).Append(", ").Append(state.Charges).Append('/')
                    .Append(spells[s].MaxCharges).Append(" charges, +").Append(state.BonusCharges).Append(" bonus, ").Append(state.Progress)
                    .Append('/').Append(spells[s].ManaCost).Append(state.Paused ? ", charging off" : string.Empty);
            }

            return text.ToString();
        }

        /// <summary>Moves the local tribe's reincarnation site to cell x z.</summary>
        [Command("shaman.move-site", "Moves the local tribe's reincarnation site to cell x z", MonoTargetType.Registry)]
        public string MoveSite(int x, int z) => _sink.Submit(new MoveSiteCommand(new CellCoord(x, z)), Origin) ? "submitted" : "not submitted";

        /// <summary>The local tribe removes its own removable effect (a swamp) near cell x z, within the effect's removal range.</summary>
        [Command("effect.remove-own", "The local tribe removes its own removable effect (a swamp) near cell x z", MonoTargetType.Registry)]
        public string RemoveOwnEffect(int x, int z) => _sink.Submit(new RemoveOwnEffectCommand(Cell(x, z)), Origin) ? "submitted" : "not submitted";

        private string Submit<T>(string spell, Func<int, T> build) where T : struct, ICommand
        {
            int index = _world.Spells.IndexOf(spell);
            if (index < 0)
            {
                return "no spell \"" + spell + "\"";
            }

            return _sink.Submit(build(index), Origin) ? "submitted" : "not submitted";
        }

        private static WorldCoord Cell(int x, int z) =>
            WorldCoord.FromUnits((x * MapMetrics.UnitsPerCell) + (MapMetrics.UnitsPerCell / 2), (z * MapMetrics.UnitsPerCell) + (MapMetrics.UnitsPerCell / 2));
    }
}
