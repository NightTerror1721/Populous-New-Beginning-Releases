using System;
using System.Globalization;
using System.Text;
using Populous.AI.Parameters;
using Populous.Core.Identity;
using Populous.Core.Inspection;
using Populous.Data.AI;

namespace Populous.AI.Inspection
{
    /// <summary>
    /// The AI inspector as an <see cref="IInspectionSource"/>: the AI tribes of a match to pick from, the observed tribe's
    /// switches, the map overlay, the tabs with their badges, and what the user does (pick a parameter, set it on the Script
    /// layer, copy it for a level, filter tasks or the log). The view draws it without knowing about the AI.
    /// </summary>
    public sealed class AiInspectorSession : IInspectionSource
    {
        private static readonly AiInspectorSection[] PlanSections =
        {
            AiInspectorSection.Summary, AiInspectorSection.Economy, AiInspectorSection.Defence, AiInspectorSection.Vehicles,
        };

        private readonly AiInspector _inspector;
        private readonly IAiInspectorHost _host;
        private readonly Func<string, string> _translate;
        private AiSystem _ai;

        /// <summary>A session reading with <paramref name="inspector"/> inside <paramref name="host"/>.</summary>
        public AiInspectorSession(AiInspector inspector, IAiInspectorHost host)
        {
            _inspector = inspector ?? throw new ArgumentNullException(nameof(inspector));
            _host = host ?? throw new ArgumentNullException(nameof(host));
            _translate = host.Translate;
        }

        /// <summary>What the user picked (tab, filters, parameter); kept across tribes and matches.</summary>
        public AiInspectorState State { get; } = new AiInspectorState();

        /// <summary>The observed tribe.</summary>
        public TribeId Tribe { get; private set; }

        /// <inheritdoc />
        public bool IsAvailable => _ai != null && _ai.Count > 0;

        /// <inheritdoc />
        public bool Searchable => State.Section == AiInspectorSection.Parameters;

        /// <inheritdoc />
        public string Search
        {
            get => State.Search;
            set => State.Search = value ?? string.Empty;
        }

        private TribeAi Observed => _ai?.For(Tribe);

        /// <summary>The AI of the match on screen (null: none) and the observed tribe.</summary>
        public void Bind(AiSystem ai, TribeId tribe)
        {
            _ai = ai;
            Tribe = tribe;
        }

        /// <summary>Makes <paramref name="tribe"/> the observed tribe (called by the host when it changes it).</summary>
        public void Observe(TribeId tribe) => Tribe = tribe;

        /// <inheritdoc />
        public void BuildBar(InspectionSheet sheet)
        {
            Require(sheet);
            for (int i = 0; _ai != null && i < _ai.Count; i++)
            {
                TribeAi tribe = _ai.At(i);
                sheet.Choice(null, InspectionValue.Tribe(tribe.Tribe.Raw), tribe.Tribe == Tribe, (int)AiInspectorAction.Observe,
                    tribe.Tribe.Raw, InspectionValue.Count(tribe.Knowledge.Own.People),
                    tribe.Defeated ? InspectionTone.Bad : tribe.Enabled ? InspectionTone.Neutral : InspectionTone.Warning);
            }

            TribeAi observed = Observed;
            if (observed != null)
            {
                sheet.Choice("ai.insp.aiOn", default, observed.Enabled, (int)AiInspectorAction.ToggleAi, 0);
                sheet.Choice("ai.insp.record", default, observed.Trace.Enabled, (int)AiInspectorAction.ToggleTrace, 0);
            }

            if (!_host.HasOverlay)
            {
                return;
            }

            for (int mode = 0; mode < AiInspectorKeys.Overlays.Length; mode++)
            {
                sheet.Choice(AiInspectorKeys.Overlays[mode], default, _host.OverlayMode == mode, (int)AiInspectorAction.Overlay, mode);
            }

            if (_host.OverlayMode == 1)
            {
                for (int layer = 0; layer < AiInspectorKeys.OverlayLayers.Length; layer++)
                {
                    sheet.Choice(AiInspectorKeys.OverlayLayers[layer], default, _host.OverlayLayer == layer - 1,
                        (int)AiInspectorAction.OverlayLayer, layer - 1);
                }
            }
        }

        /// <inheritdoc />
        public void BuildTabs(InspectionSheet sheet)
        {
            Require(sheet);
            TribeAi observed = Observed;
            for (int section = 0; section < AiInspectorKeys.Sections.Length; section++)
            {
                int badge = 0;
                InspectionTone tone = InspectionTone.Neutral;
                if (observed != null)
                {
                    badge = _inspector.Badge(observed, (AiInspectorSection)section, out tone);
                }

                sheet.Choice(AiInspectorKeys.Sections[section], default, (int)State.Section == section, (int)AiInspectorAction.Section,
                    section, badge > 0 ? InspectionValue.Count(badge) : default, tone);
            }
        }

        /// <inheritdoc />
        public void BuildHeader(InspectionSheet sheet)
        {
            Require(sheet);
            TribeAi observed = Observed;
            if (observed == null)
            {
                sheet.Note(InspectionTone.Neutral, "ai.insp.noAi", "ai.insp.noAi.d", InspectionValue.Tribe(Tribe.Raw));
                return;
            }

            _inspector.BuildHeader(observed, sheet);
        }

        /// <inheritdoc />
        public void BuildBody(InspectionSheet sheet)
        {
            Require(sheet);
            TribeAi observed = Observed;
            if (observed == null)
            {
                return;
            }

            if (State.Section == AiInspectorSection.Parameters)
            {
                _inspector.BuildParameters(observed, State, sheet, _translate);
            }
            else
            {
                _inspector.BuildBody(observed, State, sheet);
            }
        }

        /// <inheritdoc />
        public void Activate(int action, int arg)
        {
            TribeAi observed = Observed;
            switch ((AiInspectorAction)action)
            {
                case AiInspectorAction.Observe:
                    if (arg >= 1 && arg <= TribeId.MaxTribes)
                    {
                        Tribe = TribeId.FromRaw(arg);
                        _host.Observe(Tribe);
                    }

                    break;
                case AiInspectorAction.ToggleAi:
                    if (observed != null)
                    {
                        observed.Enabled = !observed.Enabled;
                    }

                    break;
                case AiInspectorAction.ToggleTrace:
                    if (observed != null)
                    {
                        observed.Trace.Enabled = !observed.Trace.Enabled;
                    }

                    break;
                case AiInspectorAction.Overlay:
                    if (_host.HasOverlay)
                    {
                        _host.OverlayMode = arg;
                    }

                    break;
                case AiInspectorAction.OverlayLayer:
                    if (_host.HasOverlay)
                    {
                        _host.OverlayLayer = arg;
                    }

                    break;
                case AiInspectorAction.Section:
                    Open((AiInspectorSection)arg);
                    break;
                case AiInspectorAction.SelectParameter:
                    bool again = State.Section == AiInspectorSection.Parameters && State.Selected == arg;
                    State.Selected = again ? -1 : arg;
                    if (!again && observed != null && !IsShown(observed, arg))
                    {
                        State.Search = string.Empty; // the link's parameter must be on screen
                        State.ChangedOnly = false;
                    }

                    Open(AiInspectorSection.Parameters);
                    break;
                case AiInspectorAction.ChangedOnly:
                    State.ChangedOnly = !State.ChangedOnly;
                    break;
                case AiInspectorAction.ResetParameter:
                    if (observed != null && IsParameter(observed, arg) && observed.Parameters.IsSet(arg, AiParameterLayer.Script))
                    {
                        observed.Parameters.Reset(arg, AiParameterLayer.Script);
                    }

                    break;
                case AiInspectorAction.CopyJson:
                case AiInspectorAction.CopyLua:
                    if (observed != null && IsParameter(observed, arg))
                    {
                        _host.Copy(Snippet(observed, arg, arg + 1, (AiInspectorAction)action == AiInspectorAction.CopyLua, false));
                    }

                    break;
                case AiInspectorAction.CopyAllJson:
                case AiInspectorAction.CopyAllLua:
                    if (observed != null)
                    {
                        _host.Copy(Snippet(observed, 0, observed.Parameters.Catalog.Count, (AiInspectorAction)action == AiInspectorAction.CopyAllLua, true));
                    }

                    break;
                case AiInspectorAction.TaskFilter:
                    State.Tasks = (AiTaskFilter)arg;
                    break;
                case AiInspectorAction.LogFilter:
                    State.Log = (AiLogFilter)arg;
                    break;
                case AiInspectorAction.ToggleModule:
                    if (observed != null && arg > 0 && arg <= ushort.MaxValue)
                    {
                        var module = new AiModuleId((ushort)arg);
                        observed.SetModuleEnabled(module, !observed.IsModuleEnabled(module));
                    }

                    break;
            }
        }

        /// <inheritdoc />
        public void Submit(int action, int arg, string text)
        {
            TribeAi observed = Observed;
            if ((AiInspectorAction)action != AiInspectorAction.SetParameter || observed == null || !IsParameter(observed, arg))
            {
                return;
            }

            string value = text?.Trim();
            AiParameterDefinition definition = observed.Parameters.Catalog[arg];
            if (definition.Type == AiParameterType.Bool && (value == "true" || value == "false"))
            {
                observed.SetParameter(arg, value == "true" ? 1 : 0);
            }
            else if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number))
            {
                // A ticks value is in ticks of the match: SetParameter converts it to the authored 48/s range, then clamps.
                observed.SetParameter(arg, definition.Type == AiParameterType.Ticks ? number : definition.Clamp(number));
            }
        }

        private static void Require(InspectionSheet sheet)
        {
            if (sheet == null)
            {
                throw new ArgumentNullException(nameof(sheet));
            }
        }

        private static bool IsParameter(TribeAi ai, int index) => index >= 0 && index < ai.Parameters.Catalog.Count;

        // Opens a tab; a map overlay that is on follows it (the base plan for the economy tabs, tasks for the military ones).
        private void Open(AiInspectorSection section)
        {
            State.Section = section;
            if (!_host.HasOverlay || _host.OverlayMode == 0 || _host.OverlayMode == 1)
            {
                return;
            }

            if (Array.IndexOf(PlanSections, section) >= 0)
            {
                _host.OverlayMode = 3;
            }
            else if (section == AiInspectorSection.Military || section == AiInspectorSection.Tasks)
            {
                _host.OverlayMode = 2;
            }
        }

        // True when the parameters tab as filtered now lists parameter index.
        private bool IsShown(TribeAi ai, int index)
        {
            if (!IsParameter(ai, index))
            {
                return true;
            }

            if (State.ChangedOnly && ai.Parameters.SourceOf(index) == AiParameterLayer.Default)
            {
                return false;
            }

            string search = State.Search;
            if (string.IsNullOrEmpty(search) || ai.Parameters.Catalog[index].Id.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }

            string name = _translate(_inspector.ParameterKey(index) ?? string.Empty);
            return name != null && name.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        // Level JSON (the tribe's "ai" block) or Lua for parameters [from, to): all of them, or only Script-layer ones.
        // Copying is a user action, not a refresh: it may allocate.
        private static string Snippet(TribeAi ai, int from, int to, bool lua, bool scriptOnly)
        {
            AiParameters parameters = ai.Parameters;
            var text = new StringBuilder();
            if (!lua)
            {
                text.Append("\"parameters\": {");
            }

            bool first = true;
            for (int i = from; i < to; i++)
            {
                if (scriptOnly && !parameters.IsSet(i, AiParameterLayer.Script))
                {
                    continue;
                }

                string id = parameters.Catalog[i].Id;
                int raw = lua ? parameters.Get(i) : parameters.GetAuthored(i); // JSON content is authored at 48/s; Lua gives match ticks
                string value = parameters.Catalog[i].Type == AiParameterType.Bool
                    ? (raw != 0 ? "true" : "false")
                    : raw.ToString(CultureInfo.InvariantCulture);
                if (lua)
                {
                    text.Append("pop.tribe(").Append(ai.Tribe.Raw.ToString(CultureInfo.InvariantCulture)).Append(").ai:set(\"").Append(id)
                        .Append("\", ").Append(value).Append(")\n");
                }
                else
                {
                    text.Append(first ? "\n  \"" : ",\n  \"").Append(id).Append("\": ").Append(value);
                }

                first = false;
            }

            if (!lua)
            {
                text.Append(first ? "}" : "\n}");
            }

            return text.ToString();
        }
    }
}
