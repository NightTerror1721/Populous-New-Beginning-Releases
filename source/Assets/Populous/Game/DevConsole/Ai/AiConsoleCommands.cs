using System;
using System.Globalization;
using System.Text;
using Populous.AI;
using Populous.AI.Tactics;
using Populous.AI.Trace;
using Populous.Core.Identity;
using Populous.Data.AI;
using Populous.Simulation.Commands;
using Populous.Simulation.Commands.Debug;
using QFSW.QC;

namespace Populous.DevConsole.Ai
{
    /// <summary>
    /// The computer AI in the developer console (plan F15.12): <c>ai.list</c>, <c>ai.show</c>, <c>ai.tasks</c>,
    /// <c>ai.goal</c>, <c>ai.tactic</c>, <c>ai.character</c>, <c>ai.centre</c>, <c>ai.enable</c>, <c>ai.overlay</c>. Reading is free;
    /// changes are checked here for a clear message, then sent as the <c>debug.extension</c> cheat to the AI's
    /// <see cref="AiDebugTarget"/>, so they apply inside the next tick and stay in the replay (first-release plan, PR A).
    /// </summary>
    public sealed class AiConsoleCommands
    {
        private static readonly string[] ModuleNames =
        {
            "strategist", "tactics", "openings", "base", "economy", "wood", "construction", "training", "defence", "military",
            "spells", "terrain", "transport", "scouting",
        };

        private static readonly AiModuleId[] ModuleIds =
        {
            AiModuleId.Strategist, AiModuleId.Tactics, AiModuleId.Openings, AiModuleId.Base, AiModuleId.Economy, AiModuleId.Wood,
            AiModuleId.Construction, AiModuleId.Training, AiModuleId.Defence, AiModuleId.Military, AiModuleId.Spells,
            AiModuleId.Terrain, AiModuleId.Transport, AiModuleId.Scouting,
        };

        private static readonly string[] OverlayModes = { "off", "influence", "tasks", "plan" };

        private static readonly string[] OverlayLayers = { "control", "own", "enemy", "threat", "danger", "value", "enemyvalue" };

        private readonly AiSystem _ai;
        private readonly AiCharacterCatalog _characters;
        private readonly Func<int, int, int, bool> _showOverlay;
        private readonly ICommandSink _sink;
        private readonly ConsoleTribe _local;

        /// <summary>
        /// Commands for <paramref name="ai"/>; <paramref name="characters"/> names what <c>ai.character</c> can set;
        /// <paramref name="showOverlay"/> (tribe, mode 0-3, influence layer −1 control or 0-5) drives the view's AI debug
        /// overlay and answers whether there is one to draw on (null: none). Changes go to <paramref name="sink"/> for the tribe of
        /// <paramref name="local"/> (null sink: the changing commands answer that they cannot run).
        /// </summary>
        public AiConsoleCommands(AiSystem ai, AiCharacterCatalog characters, Func<int, int, int, bool> showOverlay = null,
            ICommandSink sink = null, ConsoleTribe local = null)
        {
            _sink = sink;
            _local = local;
            _ai = ai ?? throw new ArgumentNullException(nameof(ai));
            _characters = characters ?? AiCharacterCatalog.Empty;
            _showOverlay = showOverlay;
        }

        /// <summary>Every AI tribe: on or off, strategy mode, character and skill.</summary>
        [Command("ai.list", "AI tribes: on/off, strategy mode, character, skill", MonoTargetType.Registry)]
        public string List()
        {
            var text = new StringBuilder();
            text.Append(_ai.Count.ToString(CultureInfo.InvariantCulture)).Append(" AI tribes");
            for (int i = 0; i < _ai.Count; i++)
            {
                TribeAi tribe = _ai.At(i);
                text.Append("\n  ").Append(tribe.Tribe.Raw.ToString(CultureInfo.InvariantCulture)).Append(": ")
                    .Append(tribe.Enabled ? "on" : "off").Append(", ").Append(tribe.Strategy).Append(", ")
                    .Append(tribe.Character == null ? "no character" : tribe.Character.Id).Append(", skill ")
                    .Append(tribe.Skill.ToString(CultureInfo.InvariantCulture));
            }

            return text.ToString();
        }

        /// <summary>One tribe's AI: strategy, goals and scores, target, people, wood, threats, tactics, modules.</summary>
        [Command("ai.show", "One AI tribe: goals, target, people, wood, threats, tactics, modules", MonoTargetType.Registry)]
        public string Show(int tribe)
        {
            if (!TryTribe(tribe, out TribeAi ai, out string error))
            {
                return error;
            }

            var text = new StringBuilder();
            AiStateReport.AppendState(text, ai);
            return text.ToString();
        }

        /// <summary>One tribe's live tasks (kind, class, status, phase, claimed units, age) and squads.</summary>
        [Command("ai.tasks", "Live tasks and squads of an AI tribe", MonoTargetType.Registry)]
        public string Tasks(int tribe)
        {
            if (!TryTribe(tribe, out TribeAi ai, out string error))
            {
                return error;
            }

            var text = new StringBuilder();
            AiStateReport.AppendTasks(text, ai);
            return text.ToString();
        }

        /// <summary>
        /// Pushes <paramref name="goal"/> on the tribe for <paramref name="seconds"/> (0 = until cleared) and sets Guided;
        /// <c>auto</c> clears the pushed goals and gives the strategist back its choice.
        /// </summary>
        [Command("ai.goal", "Push a goal on an AI tribe (Guided) for n seconds (0 = until cleared), or 'auto'", MonoTargetType.Registry)]
        public string Goal(int tribe, string goal, int seconds = 0)
        {
            if (!TryTribe(tribe, out TribeAi ai, out string error))
            {
                return error;
            }

            if (string.Equals(goal, "auto", StringComparison.OrdinalIgnoreCase))
            {
                return Send(tribe, AiDebugOp.AutoGoals, 0, 0, ": Auto");
            }

            if (!Enum.TryParse(goal, true, out AiGoal parsed) || !Enum.IsDefined(typeof(AiGoal), parsed))
            {
                return "goal must be one of " + string.Join(", ", Enum.GetNames(typeof(AiGoal))) + " or auto";
            }

            if (seconds < 0)
            {
                return "seconds must be 0 or more";
            }

            return Send(tribe, AiDebugOp.PushGoal, (long)parsed, seconds, ": " + parsed + " pushed (Guided; the strategist takes it at its next think)");
        }

        /// <summary>Starts <paramref name="tactic"/> (catalogue id) on the tribe now; <c>list</c> shows weights and state.</summary>
        [Command("ai.tactic", "Run a tactic on an AI tribe now (catalogue id), or 'list'", MonoTargetType.Registry)]
        public string Tactic(int tribe, string tactic)
        {
            if (!TryTribe(tribe, out TribeAi ai, out string error))
            {
                return error;
            }

            if (!(ai.Module(AiModuleId.Tactics) is TacticsModule tactics))
            {
                return "tribe " + tribe.ToString(CultureInfo.InvariantCulture) + " has no tactic runner (strategist off)";
            }

            AiContext context = ai.Context();
            if (string.Equals(tactic, "list", StringComparison.OrdinalIgnoreCase))
            {
                var text = new StringBuilder();
                for (int t = 1; t < TacticLibrary.Count; t++)
                {
                    var id = (TacticId)t;
                    TacticInfo info = TacticLibrary.Info(id);
                    text.Append(t == 1 ? string.Empty : "\n").Append(info.Name).Append(" tier ").Append(info.Tier.ToString(CultureInfo.InvariantCulture))
                        .Append(", weight ").Append(tactics.Weight(id, context).ToString(CultureInfo.InvariantCulture))
                        .Append(TacticLibrary.Tactic(id) == null ? ", not implemented" : string.Empty)
                        .Append(tactics.IsRunning(id) ? ", running" : string.Empty);
                }

                return text.ToString();
            }

            if (!TacticLibrary.TryParse(tactic, out TacticId parsed))
            {
                return "no tactic '" + tactic + "' (ai.tactic <tribe> list)";
            }

            return Send(tribe, AiDebugOp.RunTactic, (long)parsed, 0,
                ": " + tactic + " runs next tick (unless not implemented, already running, no free slot or not possible then)");
        }

        /// <summary>Gives the tribe the character <paramref name="character"/> (its parameters and weights).</summary>
        [Command("ai.character", "Set an AI tribe's character (id from characters.json)", MonoTargetType.Registry)]
        public string Character(int tribe, string character)
        {
            if (!TryTribe(tribe, out TribeAi ai, out string error))
            {
                return error;
            }

            int found = -1;
            for (int i = 0; i < _characters.Count && found < 0; i++)
            {
                if (string.Equals(_characters[i].Id, character, StringComparison.OrdinalIgnoreCase))
                {
                    found = i;
                }
            }

            if (found < 0)
            {
                var names = new string[_characters.Count];
                for (int i = 0; i < names.Length; i++)
                {
                    names[i] = _characters[i].Id;
                }

                return "no character '" + character + "'; one of " + string.Join(", ", names);
            }

            return Send(tribe, AiDebugOp.SetCharacter, found, 0, ": " + _characters[found].Id);
        }

        /// <summary>
        /// Fixes an AI tribe's base centre on cell (<paramref name="x"/>, <paramref name="z"/>) as a level or script would
        /// (the AI keeps it; out of reach it starts with a tower there), or gives it back to the AI with x = -1.
        /// </summary>
        [Command("ai.centre", "Fix an AI tribe's base centre on cell x z (as a script would), or x = -1 to give it back", MonoTargetType.Registry)]
        public string Centre(int tribe, int x, int z)
        {
            if (!TryTribe(tribe, out TribeAi ai, out string error))
            {
                return error;
            }

            if (x < 0)
            {
                return Send(tribe, AiDebugOp.ReleaseCentre, 0, 0, ": centre back to the AI");
            }

            int cells = ai.Context().View.Map.Metrics.CellsPerSide;
            if (z < 0 || x >= cells || z >= cells)
            {
                return "x and z must be cells of the map (0 … " + (cells - 1).ToString(CultureInfo.InvariantCulture) + ")";
            }

            return Send(tribe, AiDebugOp.FixCentre, x, z, ": centre fixed on " + x.ToString(CultureInfo.InvariantCulture) + ", "
                + z.ToString(CultureInfo.InvariantCulture));
        }

        /// <summary>
        /// Switches the tribe's whole AI (<paramref name="module"/> empty) or one of its modules on or off.
        /// </summary>
        [Command("ai.enable", "Switch an AI tribe (or one module of it) on or off", MonoTargetType.Registry)]
        public string Enable(int tribe, bool on, string module = "")
        {
            if (!TryTribe(tribe, out TribeAi ai, out string error))
            {
                return error;
            }

            if (string.IsNullOrEmpty(module))
            {
                return Send(tribe, AiDebugOp.Enable, on ? 1 : 0, 0, on ? ": AI on" : ": AI off");
            }

            int index = Array.FindIndex(ModuleNames, name => string.Equals(name, module, StringComparison.OrdinalIgnoreCase));
            if (index < 0)
            {
                return "module must be one of " + string.Join(", ", ModuleNames);
            }

            if (ai.Module(ModuleIds[index]) == null)
            {
                return "tribe " + tribe.ToString(CultureInfo.InvariantCulture) + " has no " + ModuleNames[index] + " module";
            }

            return Send(tribe, AiDebugOp.Enable, on ? 1 : 0, ModuleIds[index].Value, ": " + ModuleNames[index] + (on ? " on" : " off"));
        }

        /// <summary>
        /// Draws what an AI tribe thinks over the map: <c>influence</c> (one layer around the camera's focus, <c>control</c> by
        /// default), <c>tasks</c> (claimed units to their task targets, squads) or <c>plan</c> (base, radii, defence posts,
        /// tower sites); <c>off</c> hides it. Presentation only.
        /// </summary>
        [Command("ai.overlay", "Draw an AI tribe's influence/tasks/plan over the map, or 'off'", MonoTargetType.Registry)]
        public string Overlay(int tribe, string mode, string layer = "control")
        {
            if (_showOverlay == null)
            {
                return "no AI overlay in this view";
            }

            int modeIndex = Array.FindIndex(OverlayModes, name => string.Equals(name, mode, StringComparison.OrdinalIgnoreCase));
            if (modeIndex < 0)
            {
                return "mode must be one of " + string.Join(", ", OverlayModes);
            }

            int layerIndex = Array.FindIndex(OverlayLayers, name => string.Equals(name, layer, StringComparison.OrdinalIgnoreCase));
            if (layerIndex < 0)
            {
                return "layer must be one of " + string.Join(", ", OverlayLayers);
            }

            if (modeIndex == 0)
            {
                _showOverlay(tribe, 0, layerIndex - 1);
                return "AI overlay off";
            }

            if (!TryTribe(tribe, out _, out string error))
            {
                return error;
            }

            if (!_showOverlay(tribe, modeIndex, layerIndex - 1))
            {
                return "no map shown yet: nothing to draw on";
            }

            return "AI overlay: tribe " + tribe.ToString(CultureInfo.InvariantCulture) + " " + OverlayModes[modeIndex]
                + (modeIndex == 1 ? " " + OverlayLayers[layerIndex] : string.Empty);
        }

        // Sends the change as the debug.extension cheat; it applies at the next tick (or is refused there: cheats off).
        private string Send(int tribe, AiDebugOp op, long arg0, long arg1, string done)
        {
            if (_sink == null)
            {
                return "no command sink: AI changes need a running match";
            }

            var origin = new CommandOrigin(_local?.Tribe ?? TribeId.FromRaw(1), CommandSource.DevConsole);
            bool submitted = _sink.Submit(new DebugExtensionCommand(AiDebugTarget.Id, (ushort)op, TribeId.FromRaw(tribe), arg0, arg1), origin);
            return submitted
                ? "tribe " + tribe.ToString(CultureInfo.InvariantCulture) + done + " (cheat, next tick)"
                : "not sent (the match refused the command)";
        }

        private bool TryTribe(int raw, out TribeAi ai, out string error)
        {
            ai = null;
            error = null;
            if (raw < 1 || raw > TribeId.MaxTribes)
            {
                error = "tribe must be 1-" + TribeId.MaxTribes.ToString(CultureInfo.InvariantCulture);
                return false;
            }

            ai = _ai.For(TribeId.FromRaw(raw));
            if (ai == null)
            {
                error = "tribe " + raw.ToString(CultureInfo.InvariantCulture) + " has no AI";
                return false;
            }

            return true;
        }
    }
}
