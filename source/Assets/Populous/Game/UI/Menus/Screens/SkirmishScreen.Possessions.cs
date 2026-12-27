using System;
using System.Collections.Generic;
using System.Globalization;
using Populous.Data.Content;
using Populous.Data.Levels;
using Populous.Data.Skirmish;
using UnityEngine;

namespace Populous.UI.Menus.Screens
{
    /// <summary>
    /// Start possessions on the skirmish screen (plan F19.6 §9.3): the Rules tab's preset list (start-presets.json, then
    /// "custom" while edited counts are in use) and an editor dialog, one slider per unit kind and per building kind, for the
    /// general possessions or one seat's (the seat dialog's list starts with "general"). The shaman is always placed.
    /// </summary>
    public sealed partial class SkirmishScreen
    {
        /// <summary>The possessions dialog's screen id.</summary>
        public const string PossessionsScreenId = "skirmishPossessions";

        private readonly List<string> _presetIds = new List<string>();
        private readonly List<string> _seatPresetIds = new List<string>();
        private StartPresets _startPresets = StartPresets.Default;
        private readonly List<SkirmishIssue> _fitIssues = new List<SkirmishIssue>();
        private int _possessionsSeat; // 0 = the general possessions
        private int _fitKey = -1;
        private int _gargoyleSpread = SkirmishBuild.NoGargoyle;
        private bool _gargoyleMissing; // the last build looked for a site and found none

        private void LoadPresets()
        {
            try
            {
                _startPresets = _content.ReadStartPresets() ?? StartPresets.Default;
            }
            catch (Exception e) when (e is ContentFormatException || e is System.IO.IOException || e is ArgumentException)
            {
                UnityEngine.Debug.LogWarning("[Skirmish] start presets: " + e.Message + " (the shipped ones are used).");
                _startPresets = StartPresets.Default;
            }

            _presetIds.Clear();
            _seatPresetIds.Clear();
            _seatPresetIds.Add("general");
            foreach (StartPossessions p in _startPresets.All)
            {
                _presetIds.Add(p.Preset);
                _seatPresetIds.Add(p.Preset);
            }

            _presetIds.Add(StartPossessions.CustomId);
            _seatPresetIds.Add(StartPossessions.CustomId);
        }

        private void RegisterPossessions(SettingBinding b, ActionRegistry a)
        {
            b.RegisterChoice("skirmish.troops", () => (_draft?.StartPossessions ?? StartPossessions.Map).Preset,
                v => Edit(() => _draft.StartPossessions = Chosen(v, _draft.StartPossessions)), () => _presetIds);
            b.RegisterChoice("skirmish.edit.troops", () => EditSeatB?.StartPossessions?.Preset ?? "general",
                v => EditOfSeat(seat => seat.StartPossessions = v == "general" ? null
                    : Chosen(v, seat.StartPossessions ?? _draft.StartPossessions)), () => _seatPresetIds);
            a.Register("skirmish.possessions", (c, arg) =>
            {
                _possessionsSeat = arg == "seat" ? _editSeat : 0;
                _host.Open(PossessionsScreenId);
            });
            b.RegisterText("skirmish.pos.title", () => _possessionsSeat == 0
                ? Text("ui.skirmish.posGeneral", "Start possessions: every player")
                : string.Format(CultureInfo.InvariantCulture, Text("ui.skirmish.posSeat", "Start possessions: player {0}"), _possessionsSeat));
            b.RegisterText("skirmish.pos.total", () =>
            {
                StartPossessions p = EditedPossessions();
                return p.MapDefault
                    ? Text("ui.skirmish.posMap", "The map's own people and buildings.")
                    : string.Format(CultureInfo.InvariantCulture, Text("ui.skirmish.posTotal", "Shaman + {0} people, {1} buildings"),
                        p.UnitTotal, p.BuildingTotal);
            });
            foreach (string kind in StartPossessions.UnitKinds)
            {
                b.RegisterInt("skirmish.pos.unit." + kind, () => Counted(EditedPossessions()).Units(kind),
                    v => EditPossessions(p => Counted(p).WithUnits(kind, Clamp(v, StartPossessions.MaxUnits))));
            }

            foreach (string kind in StartPossessions.BuildingKinds)
            {
                b.RegisterInt("skirmish.pos.building." + kind, () => Counted(EditedPossessions()).Buildings(kind),
                    v => EditPossessions(p => Counted(p).WithBuildings(kind, Clamp(v, StartPossessions.MaxBuildings))));
            }
        }

        // A preset by id; "custom" keeps the current counts (the map's become the generator's classic ones to edit).
        private StartPossessions Chosen(string id, StartPossessions current)
        {
            if (id == StartPossessions.CustomId)
            {
                StartPossessions counted = Counted(current ?? StartPossessions.Map);
                return counted.Preset == StartPossessions.CustomId ? counted : counted.WithUnits("brave", counted.Units("brave"));
            }

            return _startPresets.Find(id) ?? StartPossessions.Map;
        }

        // Counts to edit: the map's possessions start from the classic preset (shaman + 8 braves + a hut).
        private StartPossessions Counted(StartPossessions p) =>
            p.MapDefault ? _startPresets.Find("classic") ?? StartPresets.Default.Find("classic") : p;

        private StartPossessions EditedPossessions()
        {
            if (_draft == null)
            {
                return StartPossessions.Map;
            }

            return _possessionsSeat == 0 ? _draft.StartPossessions
                : EditSeatOf(_possessionsSeat)?.StartPossessions ?? _draft.StartPossessions;
        }

        private void EditPossessions(Func<StartPossessions, StartPossessions> change) => Edit(() =>
        {
            if (_possessionsSeat == 0)
            {
                _draft.StartPossessions = change(_draft.StartPossessions);
                return;
            }

            SkirmishSeat.Builder seat = EditSeatOf(_possessionsSeat);
            if (seat != null)
            {
                seat.StartPossessions = change(seat.StartPossessions ?? _draft.StartPossessions);
            }
        });

        // Start buildings that find no room on the drawn map (a warning: the match starts with what fits), cached per picture
        // and edit.
        private void AppendFitIssues(System.Text.StringBuilder text)
        {
            EnsureFit();
            foreach (SkirmishIssue issue in _fitIssues)
            {
                if (text.Length > 0)
                {
                    text.Append("  ·  ");
                }

                text.Append(issue.Kind == SkirmishIssueKind.GargoyleNoSite
                    ? Text("ui.skirmish.issue.GargoyleNoSite", "The victory gargoyle finds no room")
                    : string.Format(CultureInfo.InvariantCulture,
                        Text("ui.skirmish.issue.StartBaseDoesNotFit", "{1} start buildings do not fit (player {0})"), issue.Seat, issue.Id));
            }
        }

        // Builds the previewed match once per change: start buildings that do not fit, the gargoyle's site and spread.
        private void EnsureFit()
        {
            int key = unchecked(((_preview?.Version ?? 0) * 31) + _edits);
            if (key == _fitKey)
            {
                return;
            }

            _fitKey = key;
            _fitIssues.Clear();
            _gargoyleSpread = SkirmishBuild.NoGargoyle;
            _gargoyleMissing = false;
            try
            {
                SkirmishSetup setup = _draft?.Build();
                LevelDefinition level = _preview?.Level;
                if (setup != null && level != null && level.Tribes.Count == setup.Seats.Count
                    && (HasStartBuildings(setup) || setup.VictoryGargoyle != null))
                {
                    SkirmishBuild build = SkirmishLevelBuilder.Build(setup, level, 0, _definitions);
                    SkirmishSetup.AddFitIssues(build, _fitIssues, setup.Seats.Count);
                    _gargoyleSpread = build.GargoyleSpreadPercent;
                    _gargoyleMissing = build.GargoyleMissing;
                }
            }
            catch (ArgumentException)
            {
                // an unfinished edit: Revalidate reports it
            }
        }

        private static bool HasStartBuildings(SkirmishSetup setup)
        {
            if (!setup.StartPossessions.MapDefault && setup.StartPossessions.BuildingTotal > 0)
            {
                return true;
            }

            foreach (SkirmishSeat seat in setup.Seats)
            {
                if (seat.StartPossessions != null && !seat.StartPossessions.MapDefault && seat.StartPossessions.BuildingTotal > 0)
                {
                    return true;
                }
            }

            return false;
        }

        private SkirmishSeat.Builder EditSeatOf(int seat) => _draft != null && seat >= 1 && seat <= _draft.Sites ? _draft.Seat(seat) : null;

        private static int Clamp(int v, int max) => v < 0 ? 0 : v > max ? max : v;
    }
}
