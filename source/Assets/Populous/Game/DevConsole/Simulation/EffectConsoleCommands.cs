using System;
using System.Globalization;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation;
using Populous.Simulation.Commands;
using Populous.Simulation.Commands.Debug;
using QFSW.QC;

namespace Populous.DevConsole.Simulation
{
    /// <summary>
    /// Effects and harm in the developer console (plan F10.3, F10.5), all cheats: <c>fx.spawn</c> spawns an effect on a cell,
    /// <c>fx.cue</c> plays one cue there, <c>fx.gallery</c> plays every cue of the content on a grid around a cell (the effect
    /// gallery), <c>armageddon</c> starts the mode on a cell, <c>unit.damage</c> and <c>unit.kill</c> harm the unit in a slot, <c>combat.fight</c> starts a fight (plan F11.3).
    /// </summary>
    public sealed class EffectConsoleCommands
    {
        private readonly ICommandSink _sink;
        private readonly IWorldView _world;
        private readonly ConsoleTribe _local;

        /// <summary>Commands for the match seen through <paramref name="world"/>, acting for the tribe of <paramref name="local"/> (moves with the local seat).</summary>
        public EffectConsoleCommands(ICommandSink sink, IWorldView world, ConsoleTribe local)
        {
            _sink = sink ?? throw new ArgumentNullException(nameof(sink));
            _world = world ?? throw new ArgumentNullException(nameof(world));
            _local = local ?? throw new ArgumentNullException(nameof(local));
        }

        private CommandOrigin Origin => new CommandOrigin(_local.Tribe, CommandSource.Human);

        /// <summary>Spawns an effect on cell x z, <paramref name="height"/> above the ground.</summary>
        [Command("fx.spawn", "Spawns the effect on cell x z, optionally that high above the ground, for the local tribe (cheat)", MonoTargetType.Registry)]
        public string Spawn(string effect, int x, int z, int height = 0)
        {
            if (!_world.Definitions.Content.TryFindEffect(effect, out int index))
            {
                return _world.Definitions.Content.Tables.Cues.TryGet(effect, out _)
                    ? "\"" + effect + "\" is a cue, not an effect: play it with fx.cue (fx.list shows the effects)"
                    : "no effect \"" + effect + "\" (fx.list shows the effects)";
            }

            return _sink.Submit(new DebugEffectCommand(index, false, Cell(x, z), height), Origin) ? "submitted" : "not submitted";
        }

        /// <summary>Starts Armageddon on cell x z for the local tribe (plan F11.5.7; the spell's effect, so its rules apply).</summary>
        [Command("armageddon", "Starts Armageddon on cell x z for the local tribe; random 1 draws the armies at random (cheat)", MonoTargetType.Registry)]
        public string Armageddon(int x, int z, int random = 0) => Spawn(random != 0 ? "armageddon-random-armies" : "armageddon", x, z);

        /// <summary>Plays one cue on cell x z, <paramref name="height"/> above the ground.</summary>
        [Command("fx.cue", "Plays the cue on cell x z, optionally that high above the ground (cheat)", MonoTargetType.Registry)]
        public string Cue(string cue, int x, int z, int height = 0)
        {
            if (!_world.Definitions.Content.Tables.Cues.TryGet(cue, out int index))
            {
                return "no cue \"" + cue + "\" in the content (fx.gallery lists the cues)";
            }

            return _sink.Submit(new DebugEffectCommand(index, true, Cell(x, z), height), Origin) ? "submitted" : "not submitted";
        }

        /// <summary>The effects fx.spawn knows, optionally only those whose id contains <paramref name="filter"/>.</summary>
        [Command("fx.list", "Lists the effects fx.spawn can spawn (optionally those containing the filter)", MonoTargetType.Registry)]
        public string List(string filter = null)
        {
            var ids = new System.Collections.Generic.List<string>();
            foreach (Populous.Data.Definitions.EffectDefinition effect in _world.Definitions.Source.Effects)
            {
                if (string.IsNullOrEmpty(filter) || effect.Id.Contains(filter))
                {
                    ids.Add(effect.Id);
                }
            }

            return ids.Count.ToString(CultureInfo.InvariantCulture) + " effects: " + string.Join(", ", ids);
        }

        /// <summary>Plays every cue of the content, one per cell, rows of <paramref name="columns"/> from cell x z.</summary>
        [Command("fx.gallery", "Plays every cue of the content on a grid from cell x z (cheat)", MonoTargetType.Registry)]
        public string Gallery(int x, int z, int columns = 8)
        {
            var cues = _world.Definitions.Content.Tables.Cues;
            columns = Math.Max(1, columns);
            int sent = 0;
            for (int i = 0; i < cues.Count; i++)
            {
                if (_sink.Submit(new DebugEffectCommand(i, true, Cell(x + (2 * (i % columns)), z + (2 * (i / columns)))), Origin))
                {
                    sent++;
                }
            }

            return sent.ToString(CultureInfo.InvariantCulture) + " cues (play one with fx.cue; fx.list shows the effects for fx.spawn): "
                + string.Join(", ", cues.Names);
        }

        /// <summary>Takes health from the unit in slot n.</summary>
        [Command("unit.damage", "Takes health from the unit in slot n (cheat)", MonoTargetType.Registry)]
        public string Damage(int slot, int amount, string death = null) => Harm(slot, Math.Max(1, amount), death);

        /// <summary>Kills the unit in slot n.</summary>
        [Command("unit.kill", "Kills the unit in slot n with a death (cheat)", MonoTargetType.Registry)]
        public string Kill(int slot, string death = null) => Harm(slot, 0, death);

        /// <summary>The unit in slot <paramref name="attacker"/> starts a fight with the unit in slot <paramref name="target"/>.</summary>
        [Command("combat.fight", "The unit in slot a starts a fight with the unit in slot b; mode 0 walk to, 1 both walk, 2 meet (cheat)", MonoTargetType.Registry)]
        public string Fight(int attacker, int target, int mode = 0)
        {
            var units = _world.Entities.Units;
            if (attacker < 0 || attacker >= units.HighWater || !units.IsAliveSlot(attacker) || target < 0 || target >= units.HighWater
                || !units.IsAliveSlot(target))
            {
                return "no unit in one of the slots";
            }

            var command = new DebugFightCommand(units.IdAt(attacker), units.IdAt(target), (Populous.Simulation.Combat.FightStartMode)Math.Max(0, Math.Min(2, mode)));
            return _sink.Submit(command, Origin) ? "submitted" : "not submitted";
        }

        private string Harm(int slot, int amount, string death)
        {
            var units = _world.Entities.Units;
            if (slot < 0 || slot >= units.HighWater || !units.IsAliveSlot(slot))
            {
                return "no unit in slot " + slot.ToString(CultureInfo.InvariantCulture);
            }

            int index = -1;
            if (death != null && !_world.Definitions.Content.TryFindDeath(death, out index))
            {
                return "no death \"" + death + "\"";
            }

            return _sink.Submit(new DebugHarmCommand(units.IdAt(slot), amount, index), Origin) ? "submitted" : "not submitted";
        }

        private static WorldCoord Cell(int x, int z) =>
            WorldCoord.FromUnits((x * MapMetrics.UnitsPerCell) + (MapMetrics.UnitsPerCell / 2), (z * MapMetrics.UnitsPerCell) + (MapMetrics.UnitsPerCell / 2));
    }
}
