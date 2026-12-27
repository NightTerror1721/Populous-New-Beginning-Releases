using System;
using System.Collections.Generic;
using Populous.AI.Tasks;
using Populous.Core.Identity;
using Populous.Core.Inspection;
using Populous.Data.AI;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Entities;

namespace Populous.AI.Inspection
{
    /// <summary>
    /// Reads one tribe's AI and fills inspection sheets with what it is doing, by tab (plan "AI inspector", 2026-12-11):
    /// summary, economy, military, defence, spells, vehicles, tasks, parameters and log. Read-only: nothing here changes a
    /// decision or the AI hash. Texts are keys of the <c>Ui</c> table; which parameters explain a wait and how parameters
    /// group come from <see cref="AiInspectorCatalog"/>. Keys and per-parameter strings are made once per parameter
    /// catalog, so filling a sheet allocates nothing once its arrays are large enough.
    /// </summary>
    public sealed partial class AiInspector
    {
        private const string MissingGroup = "other";
        private const int MaxLogLines = 120;

        private readonly AiInspectorCatalog _catalog;
        private readonly int[] _taskCounts = new int[AiInspectorKeys.TaskKinds.Length];
        private readonly int[] _roleCounts = new int[AiInspectorKeys.Roles.Length];

        // Per parameter catalog (one per AiSetup).
        private AiParameterCatalog _parameters;
        private string[] _parameterKeys = Array.Empty<string>();
        private string[] _groupKeys = Array.Empty<string>();
        private int[][] _groupMembers = Array.Empty<int[]>();
        private readonly Dictionary<int, string> _moduleKeys = new Dictionary<int, string>();
        private readonly Dictionary<int, string> _moduleNames = new Dictionary<int, string>();
        private readonly Dictionary<long, Explanation> _explanations = new Dictionary<long, Explanation>();

        // Per match definitions (content names).
        private object _definitions;
        private string[] _spellKeys = Array.Empty<string>();
        private string[] _vehicleKeys = Array.Empty<string>();
        private string[] _buildingKeys = Array.Empty<string>();
        private int _rate = 1;
        private readonly Dictionary<string, string> _characterKeys = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>An inspector explaining with <paramref name="catalog"/> (null: groups and explanations empty).</summary>
        public AiInspector(AiInspectorCatalog catalog)
        {
            _catalog = catalog ?? AiInspectorCatalog.Empty;
            foreach (AiInspectorModule module in _catalog.Modules)
            {
                _moduleNames[module.Id] = module.Key;
                _moduleKeys[module.Id] = "ai.module." + module.Key;
            }
        }

        /// <summary>The text key of parameter <paramref name="index"/>'s name (<c>ai.param.&lt;id&gt;</c>), after a build.</summary>
        public string ParameterKey(int index) => index >= 0 && index < _parameterKeys.Length ? _parameterKeys[index] : null;

        /// <summary>The text key of module <paramref name="id"/> (null when the catalog does not name it).</summary>
        public string ModuleKey(AiModuleId id) => _moduleKeys.TryGetValue(id.Value, out string key) ? key : null;

        /// <summary>Fills <paramref name="sheet"/> with the header of <paramref name="ai"/>'s tribe.</summary>
        public void BuildHeader(TribeAi ai, InspectionSheet sheet)
        {
            Require(ai, sheet);
            Bind(ai);
            sheet.TicksPerSecond = _rate;
            Strategy.StrategyState strategy = ai.StrategyState;
            InspectionTone tone = InspectionTone.Good;
            string state = "ai.state.active";
            if (ai.Defeated)
            {
                tone = InspectionTone.Bad;
                state = "ai.state.defeated";
            }
            else if (!ai.Enabled)
            {
                tone = InspectionTone.Warning;
                state = "ai.state.off";
            }
            else if (strategy.Active && strategy.Dormant)
            {
                tone = InspectionTone.Warning;
                state = "ai.state.dormant";
            }

            string posture = strategy.Active ? AiInspectorKeys.Get(AiInspectorKeys.Postures, (int)strategy.Posture) : "ai.posture.none";
            ref InspectionItem item = ref sheet.Add(InspectionItemKind.Note);
            item.Tone = tone;
            item.Key = "ai.insp.header";
            item.Detail = "ai.insp.header.d";
            item.V0 = InspectionValue.Tribe(ai.Tribe.Raw);
            item.V1 = InspectionValue.Key(CharacterKey(ai));
            item.V2 = InspectionValue.Count(ai.Skill);
            item.V3 = InspectionValue.Key(posture);
            item.V4 = InspectionValue.Key(state);
        }

        /// <summary>Fills <paramref name="sheet"/> with the tab <paramref name="state"/> has open.</summary>
        public void BuildBody(TribeAi ai, AiInspectorState state, InspectionSheet sheet)
        {
            Require(ai, sheet);
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            Bind(ai);
            sheet.TicksPerSecond = _rate;
            Count(ai);
            switch (state.Section)
            {
                case AiInspectorSection.Summary:
                    Summary(ai, sheet);
                    break;
                case AiInspectorSection.Economy:
                    Economy(ai, sheet);
                    break;
                case AiInspectorSection.Military:
                    Military(ai, sheet);
                    break;
                case AiInspectorSection.Defence:
                    Defence(ai, sheet);
                    break;
                case AiInspectorSection.Spells:
                    Spells(ai, sheet);
                    break;
                case AiInspectorSection.Vehicles:
                    Vehicles(ai, sheet);
                    break;
                case AiInspectorSection.Tasks:
                    Tasks(ai, state, sheet);
                    break;
                case AiInspectorSection.Parameters:
                    Parameters(ai, state, sheet, null);
                    break;
                default:
                    Log(ai, state, sheet);
                    break;
            }
        }

        /// <summary>
        /// Fills the parameters tab, matching the search also against translated names (<paramref name="translate"/>: key →
        /// text; null = ids only).
        /// </summary>
        public void BuildParameters(TribeAi ai, AiInspectorState state, InspectionSheet sheet, Func<string, string> translate)
        {
            Require(ai, sheet);
            Bind(ai);
            sheet.TicksPerSecond = _rate;
            Parameters(ai, state ?? throw new ArgumentNullException(nameof(state)), sheet, translate);
        }

        /// <summary>
        /// The badge of a tab: how many things there need a look (waiting managers, threats …), 0 for none, and its tone.
        /// </summary>
        public int Badge(TribeAi ai, AiInspectorSection section, out InspectionTone tone)
        {
            if (ai == null)
            {
                throw new ArgumentNullException(nameof(ai));
            }

            tone = InspectionTone.Warning;
            switch (section)
            {
                case AiInspectorSection.Military:
                    return IsStuck(ai.Module(AiModuleId.Military) is Operations.MilitaryModule m ? m.Wait : AiWait.None) ? 1 : 0;
                case AiInspectorSection.Economy:
                    return (IsStuck(ai.Module(AiModuleId.Construction) is Operations.ConstructionModule c ? c.Wait : AiWait.None) ? 1 : 0)
                        + (IsStuck(ai.Module(AiModuleId.Training) is Operations.TrainingModule t ? t.Wait : AiWait.None) ? 1 : 0);
                case AiInspectorSection.Defence:
                    tone = InspectionTone.Bad;
                    return ai.Threats.Count;
                case AiInspectorSection.Vehicles:
                    return ai.Module(AiModuleId.Military) is Operations.MilitaryModule f && f.Wait == AiWait.Fleet ? 1 : 0;
                default:
                    return 0;
            }
        }

        // A manager waiting for something the level or the parameters may hold back (not merely done or not due yet).
        private static bool IsStuck(AiWait wait) =>
            wait == AiWait.NoBase || wait == AiWait.NoTarget || wait == AiWait.TooWeak || wait == AiWait.Fleet
            || wait == AiWait.Unavailable || wait == AiWait.NoTaskRoom;

        private static void Require(TribeAi ai, InspectionSheet sheet)
        {
            if (ai == null)
            {
                throw new ArgumentNullException(nameof(ai));
            }

            if (sheet == null)
            {
                throw new ArgumentNullException(nameof(sheet));
            }
        }

        private string CharacterKey(TribeAi ai)
        {
            if (ai.Character == null)
            {
                return "ai.character.none";
            }

            if (!_characterKeys.TryGetValue(ai.Character.Id, out string key))
            {
                key = "ai.character." + ai.Character.Id;
                _characterKeys[ai.Character.Id] = key;
            }

            return key;
        }

        // Builds the per-catalog and per-match strings the first time they are needed (and again when they change).
        private void Bind(TribeAi ai)
        {
            AiParameterCatalog parameters = ai.Parameters.Catalog;
            if (!ReferenceEquals(parameters, _parameters))
            {
                BindParameters(parameters);
            }

            IWorldView view = ai.Context().View;
            if (!ReferenceEquals(view.Definitions, _definitions))
            {
                _definitions = view.Definitions;
                IReadOnlyList<SpellDefinition> spells = view.Definitions.Source.Spells;
                _spellKeys = new string[spells.Count];
                for (int i = 0; i < spells.Count; i++)
                {
                    _spellKeys[i] = "spell:" + spells[i].Id;
                }

                _vehicleKeys = new string[view.Definitions.VehicleCount];
                for (int i = 0; i < _vehicleKeys.Length; i++)
                {
                    _vehicleKeys[i] = "ai.vehicle." + view.Definitions.Vehicle(DefinitionIndex.FromInt(i)).Id;
                }

                _buildingKeys = new string[view.Definitions.BuildingCount];
                for (int i = 0; i < _buildingKeys.Length; i++)
                {
                    _buildingKeys[i] = "building:" + view.Definitions.Building(DefinitionIndex.FromInt(i)).Id;
                }
            }

            _rate = Math.Max(1, view.Rate.TicksPerSecond);
        }

        private void BindParameters(AiParameterCatalog parameters)
        {
            _parameters = parameters;
            _parameterKeys = new string[parameters.Count];
            for (int i = 0; i < parameters.Count; i++)
            {
                _parameterKeys[i] = "ai.param." + parameters[i].Id;
            }

            // Groups in catalog order, then "other" for every parameter no group names (a mod's new ones).
            var grouped = new bool[parameters.Count];
            var keys = new List<string>();
            var members = new List<int[]>();
            foreach (AiInspectorGroup group in _catalog.Groups)
            {
                var list = new List<int>();
                foreach (string id in group.Parameters)
                {
                    int index = parameters.IndexOf(id);
                    if (index >= 0 && !grouped[index])
                    {
                        grouped[index] = true;
                        list.Add(index);
                    }
                }

                if (list.Count > 0)
                {
                    keys.Add("ai.group." + group.Id);
                    members.Add(list.ToArray());
                }
            }

            var rest = new List<int>();
            for (int i = 0; i < grouped.Length; i++)
            {
                if (!grouped[i])
                {
                    rest.Add(i);
                }
            }

            if (rest.Count > 0)
            {
                keys.Add("ai.group." + MissingGroup);
                members.Add(rest.ToArray());
            }

            _groupKeys = keys.ToArray();
            _groupMembers = members.ToArray();

            _explanations.Clear();
            var moduleIds = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (AiInspectorModule module in _catalog.Modules)
            {
                moduleIds[module.Key] = module.Id;
            }

            foreach (AiInspectorWait wait in _catalog.Waits)
            {
                if (!moduleIds.TryGetValue(wait.Module, out int module) || !Enum.TryParse(wait.Wait, false, out AiWait value))
                {
                    continue; // a mod's module or a wait this build does not have
                }

                var links = new List<int>();
                foreach (string id in wait.Parameters)
                {
                    int index = parameters.IndexOf(id);
                    if (index >= 0)
                    {
                        links.Add(index);
                    }
                }

                string key = "ai.why." + wait.Module + "." + wait.Wait;
                _explanations[ExplanationKey(module, value)] = new Explanation(key, key + ".d", links.ToArray());
            }
        }

        private static long ExplanationKey(int module, AiWait wait) => ((long)module << 8) | (byte)wait;

        // Live tasks by kind and own units by role, once per build.
        private void Count(TribeAi ai)
        {
            Array.Clear(_taskCounts, 0, _taskCounts.Length);
            AiTaskStore tasks = ai.Tasks;
            for (int slot = 0; slot < tasks.Capacity; slot++)
            {
                if (tasks.IsUsed(slot))
                {
                    int kind = (int)tasks.At(slot).Kind;
                    if (kind < _taskCounts.Length)
                    {
                        _taskCounts[kind]++;
                    }
                }
            }

            Array.Clear(_roleCounts, 0, _roleCounts.Length);
            Roster.OwnUnits units = ai.Units;
            for (int i = 0; i < units.Count; i++)
            {
                int role = (int)units.At(i).Role;
                if (role < _roleCounts.Length)
                {
                    _roleCounts[role]++;
                }
            }
        }

        private int Tasks(AiTaskKind kind) => _taskCounts[(int)kind];

        private int Role(UnitRole role) => _roleCounts[(int)role];

        // A parameter's value in the unit of its type.
        private static InspectionValue ParameterValue(AiParameterDefinition definition, int value)
        {
            switch (definition.Type)
            {
                case AiParameterType.Bool: return InspectionValue.Flag(value != 0);
                case AiParameterType.Percent: return InspectionValue.Percent(value);
                case AiParameterType.Ticks: return InspectionValue.Ticks(value);
                case AiParameterType.Turns: return InspectionValue.Turns(value);
                case AiParameterType.Cells: return InspectionValue.Cells(value);
                default: return InspectionValue.Count(value);
            }
        }

        private void LinkParameter(TribeAi ai, InspectionSheet sheet, int index)
        {
            if (index < 0 || index >= _parameterKeys.Length)
            {
                return;
            }

            sheet.AddLink(_parameterKeys[index], ParameterValue(_parameters[index], ai.Parameters.Get(index)),
                (int)AiInspectorAction.SelectParameter, index);
        }

        private void LinkParameter(TribeAi ai, InspectionSheet sheet, string id) => LinkParameter(ai, sheet, _parameters.IndexOf(id));

        // Why a manager sent nothing at its last think, as a note with the parameters that change it.
        private void WaitNote(TribeAi ai, InspectionSheet sheet, AiModuleId module, AiWait wait, InspectionValue a = default,
            InspectionValue b = default, InspectionValue c = default, InspectionValue d = default, InspectionValue e = default)
        {
            string moduleKey = ModuleKey(module);
            if (!ai.IsModuleEnabled(module))
            {
                sheet.Note(InspectionTone.Warning, "ai.why.moduleOff", "ai.why.moduleOff.d", InspectionValue.Key(moduleKey));
                sheet.AddLink("ai.insp.turnOn", default, (int)AiInspectorAction.ToggleModule, module.Value);
                return;
            }

            if (wait == AiWait.None)
            {
                sheet.Note(InspectionTone.Good, "ai.why.working", null, InspectionValue.Key(moduleKey));
                return;
            }

            InspectionTone tone = wait == AiWait.Satisfied ? InspectionTone.Good : IsStuck(wait) ? InspectionTone.Warning : InspectionTone.Neutral;
            if (_explanations.TryGetValue(ExplanationKey(module.Value, wait), out Explanation explanation))
            {
                sheet.Note(tone, explanation.Title, explanation.Body, a, b, c, d, e);
                foreach (int index in explanation.Parameters)
                {
                    LinkParameter(ai, sheet, index);
                }

                return;
            }

            sheet.Note(tone, "ai.why.generic", "ai.why.generic.d", InspectionValue.Key(moduleKey),
                InspectionValue.Key(AiInspectorKeys.Get(AiInspectorKeys.Waits, (int)wait)));
        }

        private InspectionValue TaskKind(AiTaskKind kind) => InspectionValue.Key(AiInspectorKeys.Get(AiInspectorKeys.TaskKinds, (int)kind));

        private InspectionValue SpellName(int spell) => InspectionValue.Key(spell >= 0 && spell < _spellKeys.Length ? _spellKeys[spell] : null);

        private InspectionValue TribeValue(TribeId tribe) => tribe.IsNeutral ? InspectionValue.Key("ai.insp.none") : InspectionValue.Tribe(tribe.Raw);

        private readonly struct Explanation
        {
            public Explanation(string title, string body, int[] parameters)
            {
                Title = title;
                Body = body;
                Parameters = parameters;
            }

            public string Title { get; }

            public string Body { get; }

            public int[] Parameters { get; }
        }
    }
}
