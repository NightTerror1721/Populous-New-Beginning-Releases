using System;
using System.Collections.Generic;
using System.Globalization;
using Populous.Data.Generation;

namespace Populous.UI.Menus.Screens
{
    /// <summary>
    /// The stone-head editor of the skirmish screen (plan F19.6 §9.2): the Generator tab's mode (Auto / Custom) and, in
    /// Custom, a dialog for one head at a time (spell, charges, worship seconds, people, uses) opened from the tab or a
    /// head marker of the preview. Fields start at the head's Auto values (the preview's last map); an edit stores the
    /// whole reward for that head index and never moves anything on the map.
    /// </summary>
    public sealed partial class SkirmishScreen
    {
        /// <summary>The head dialog's screen id.</summary>
        public const string HeadScreenId = "skirmishHeads";

        private static readonly string[] HeadModes = { "auto", "custom" };
        private readonly List<HeadSpell> _headSpells = new List<HeadSpell>();
        private readonly List<string> _headSpellIds = new List<string>();
        private int _editHead;

        /// <summary>The head the dialog edits (0-based).</summary>
        public int EditHead => _editHead;

        // A marker press: a site goes to the selected seat; a head opens its dialog.
        private void PressMarker(int marker)
        {
            int sites = _preview?.SiteCount ?? int.MaxValue;
            if (marker < sites)
            {
                Edit(() => _draft.TakeSite(SelectedSeat, marker));
                return;
            }

            OpenHead(marker - sites);
        }

        private void OpenHead(int head)
        {
            if (_draft == null || !_draft.IsProcedural || head < 0 || head >= HeadCount)
            {
                return;
            }

            _editHead = head;
            _host.Open(HeadScreenId);
        }

        private int HeadCount => _draft?.Procedural.Heads?.Count ?? StoneHeadSpec.Default.Count;

        private void RegisterHeadEditor(SettingBinding b, ActionRegistry a)
        {
            b.RegisterChoice("skirmish.map.headMode", () => HeadModes[(int)Heads().Mode],
                v => Edit(() => _draft.Procedural.Heads = Heads().WithMode((HeadMode)Index(HeadModes, v))), () => HeadModes);
            a.RegisterCondition("skirmish.headsCustom", arg => _draft != null && _draft.IsProcedural && Heads().Mode == HeadMode.Custom
                && Heads().Count > 0);
            a.Register("skirmish.heads", (c, arg) => OpenHead(0));
            a.Register("skirmish.head.prev", (c, arg) => _editHead = (_editHead + HeadCount - 1) % Math.Max(1, HeadCount));
            a.Register("skirmish.head.next", (c, arg) => _editHead = (_editHead + 1) % Math.Max(1, HeadCount));
            a.Register("skirmish.head.reset", (c, arg) => Edit(() => _draft.Procedural.Heads = Heads().WithCustom(_editHead, default)));
            a.Register("skirmish.head.resetAll", (c, arg) => Edit(() => _draft.Procedural.Heads = Heads().WithoutCustom()));
            b.RegisterText("skirmish.head.title", () => string.Format(CultureInfo.InvariantCulture,
                Text("ui.skirmish.headTitle", "Stone head {0} of {1}"), _editHead + 1, HeadCount)
                + (Heads().CustomOf(_editHead).IsSet ? string.Empty : "  " + Text("ui.skirmish.headAuto", "(automatic)")));
            b.RegisterChoice("skirmish.head.spell", () => EditedHead().Spell ?? string.Empty,
                v => EditHeadReward(r => Clamp(new HeadReward(v, r.Charges, r.WorshipSeconds, r.People, r.Uses))), HeadSpellIds);
            b.RegisterInt("skirmish.head.charges", () => EditedHead().Charges,
                v => EditHeadReward(r => Clamp(new HeadReward(r.Spell, Math.Max(1, v), r.WorshipSeconds, r.People, r.Uses))));
            b.RegisterInt("skirmish.head.seconds", () => EditedHead().WorshipSeconds,
                v => EditHeadReward(r => new HeadReward(r.Spell, r.Charges, Limit(v, HeadReward.MinSeconds, HeadReward.MaxSeconds), r.People, r.Uses)));
            b.RegisterInt("skirmish.head.people", () => EditedHead().People,
                v => EditHeadReward(r => new HeadReward(r.Spell, r.Charges, r.WorshipSeconds, Limit(v, 1, HeadReward.MaxPeople), r.Uses)));
            b.RegisterInt("skirmish.head.uses", () => EditedHead().Uses,
                v => EditHeadReward(r => new HeadReward(r.Spell, r.Charges, r.WorshipSeconds, r.People, Limit(v, 1, HeadReward.MaxUses))));
        }

        // The edited head's values: its custom reward, else its Auto one from the preview, else a plain default.
        private HeadReward EditedHead()
        {
            HeadReward custom = Heads().CustomOf(_editHead);
            if (custom.IsSet)
            {
                return custom;
            }

            IReadOnlyList<HeadReward> auto = _preview?.AutoHeads;
            if (auto != null && _editHead < auto.Count && auto[_editHead].IsSet)
            {
                return auto[_editHead];
            }

            HeadSpell first = _headSpells.Count > 0 ? _headSpells[0] : new HeadSpell("ghost-army", SpellTier.Low, 18000, 4);
            return HeadAuto.For(first, HeadAutoRules.Default, Heads().Uses);
        }

        private void EditHeadReward(Func<HeadReward, HeadReward> change) => Edit(() =>
        {
            if (_editHead < HeadCount)
            {
                _draft.Procedural.Heads = Heads().WithCustom(_editHead, change(EditedHead()));
            }
        });

        // Charges capped at the spell's own max (plan §9.2: 1 … spell.maxCharges).
        private HeadReward Clamp(HeadReward r)
        {
            int max = HeadSpell.TryFind(_headSpells, r.Spell, out HeadSpell spell) ? Math.Max(1, spell.MaxCharges) : HeadReward.MaxCharges;
            return r.Charges <= max ? r : new HeadReward(r.Spell, max, r.WorshipSeconds, r.People, r.Uses);
        }

        private IReadOnlyList<string> HeadSpellIds()
        {
            if (_headSpellIds.Count != _headSpells.Count)
            {
                _headSpellIds.Clear();
                foreach (HeadSpell spell in _headSpells)
                {
                    _headSpellIds.Add(spell.Id);
                }
            }

            return _headSpellIds;
        }

        private static int Limit(int v, int min, int max) => v < min ? min : v > max ? max : v;
    }
}
