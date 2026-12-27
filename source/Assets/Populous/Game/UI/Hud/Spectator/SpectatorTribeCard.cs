using System;
using System.Collections.Generic;
using System.Globalization;
using Populous.Core.Identity;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Spells;
using Populous.Spectator;
using Populous.UI.Slots.Views;
using Populous.UI.Theme;
using TMPro;
using UnityEngine;

namespace Populous.UI.Hud.Spectator
{
    /// <summary>
    /// The tribe card carousel (plan F19.7 P9): while the director tours the bases, a big card of one tribe every 20 s
    /// (<see cref="TribeCardCycle"/>) at the top left of the 3D view: name, numbers, the spells it has charged (icon and
    /// shots) and its AI's plan. Numbers come from the strip's cells; it never changes the match.
    /// </summary>
    public sealed class SpectatorTribeCard : IHudPresenter
    {
        /// <summary>Card width.</summary>
        public const int Width = 176;

        /// <summary>Card height.</summary>
        public const int Height = 78;

        /// <summary>Pixels from the 3D view's left edge.</summary>
        public const int Left = 6;

        /// <summary>Pixels from the top (under the strip and its bubbles).</summary>
        public const int Top = 82;

        /// <summary>Spell icons shown at most.</summary>
        public const int MaxSpells = 8;

        /// <summary>Spell icon size.</summary>
        public const int SpellSize = 16;

        /// <summary>Seconds between two readings of the numbers.</summary>
        public const double RefreshSeconds = 0.5;

        private static readonly Color32 NameInk = new Color32(255, 227, 154, 255);
        private static readonly Color32 TextInk = new Color32(255, 255, 255, 255);
        private static readonly Color32 SpellInk = new Color32(190, 210, 255, 255);

        private readonly RectTransform _rect;
        private readonly SlotPageGraphic _graphic;
        private readonly TribeCardCycle _cycle = new TribeCardCycle();
        private readonly TribeId[] _candidates = new TribeId[SpectatorBarLayout.MaxButtons];
        private readonly int[] _spells = new int[MaxSpells];
        private readonly int[] _shots = new int[MaxSpells];
        private readonly HudLabel[] _counts = new HudLabel[MaxSpells];
        private HudContext _context;
        private HudLabel _name;
        private HudLabel _stats;
        private HudLabel _plan;
        private HudLabel _charging;
        private HudLabel _noSpells;
        private string[] _icons = Array.Empty<string>();
        private object _iconsOf;
        private int _spellCount;
        private double _readAt = double.MinValue;
        private TribeId _drawn;
        private long _seen = long.MinValue;
        private int _seenScale = -1;

        /// <summary>Builds the card under <paramref name="layer"/> (hidden).</summary>
        public SpectatorTribeCard(RectTransform layer)
        {
            var go = new GameObject("Spectator tribe card", typeof(RectTransform));
            go.transform.SetParent(layer, false);
            _rect = (RectTransform)go.transform;
            _rect.anchorMin = _rect.anchorMax = _rect.pivot = new Vector2(0f, 1f);
            _rect.sizeDelta = new Vector2(Width, Height);
            _graphic = go.AddComponent<SlotPageGraphic>();
            _graphic.raycastTarget = false;
            go.SetActive(false);
        }

        /// <summary>Only while the match is watched (the strip shows).</summary>
        public bool Active { get; set; }

        /// <summary>The director (its Tour state starts the carousel).</summary>
        public Director Director { get; set; }

        /// <summary>The strip whose cells give the numbers.</summary>
        public SpectatorTribeBar Strip { get; set; }

        /// <summary>The AI's plans (null: no plan line).</summary>
        public IAiIntentView Plans { get; set; }

        /// <summary>The texts.</summary>
        public SpectatorTexts Texts { get; set; }

        /// <summary>The director's clock (real ms).</summary>
        public Func<long> Clock { get; set; }

        /// <summary>True when on screen.</summary>
        public bool Shown => _rect.gameObject.activeSelf;

        /// <summary>The tribe on the card, or neutral.</summary>
        public TribeId Tribe => _cycle.Shown;

        /// <summary>The name line (tests).</summary>
        public string NameText => _name?.Text.text;

        /// <summary>The numbers line (tests).</summary>
        public string StatsText => _stats?.Text.text;

        /// <summary>The plan line (tests).</summary>
        public string PlanText => _plan?.Text.text;

        /// <summary>Spell icons on the card.</summary>
        public int SpellCount => _spellCount;

        /// <summary>The card's rectangle.</summary>
        public RectTransform Rect => _rect;

        /// <inheritdoc />
        public void Bind(HudContext context)
        {
            _context = context;
            _graphic.SetAtlas(context?.Atlas);
            if (_name == null)
            {
                _name = new HudLabel(_rect, "Name", 9f, NameInk, TextAlignmentOptions.TopLeft);
                _name.Place(new RectInt(30, 4, Width - 36, 13));
                _stats = new HudLabel(_rect, "Stats", 7f, TextInk, TextAlignmentOptions.TopLeft);
                _stats.Place(new RectInt(6, 20, Width - 12, 11));
                _noSpells = new HudLabel(_rect, "No spells", 7f, SpellInk, TextAlignmentOptions.TopLeft);
                _noSpells.Place(new RectInt(6, 36, Width - 12, 11));
                _plan = new HudLabel(_rect, "Plan", 7f, TextInk, TextAlignmentOptions.TopLeft);
                _plan.Place(new RectInt(6, 53, Width - 12, 11));
                _charging = new HudLabel(_rect, "Charging", 7f, SpellInk, TextAlignmentOptions.TopLeft);
                _charging.Place(new RectInt(6, 64, Width - 12, 11));
                for (int i = 0; i < MaxSpells; i++)
                {
                    RectInt icon = SpellRect(i);
                    _counts[i] = new HudLabel(_rect, "Shots", 6f, TextInk, TextAlignmentOptions.TopLeft);
                    _counts[i].Place(new RectInt(icon.xMax - 3, icon.yMax - 7, 8, 8));
                }
            }

            TMP_FontAsset font = context?.Theme != null ? context.Theme.Font : null;
            _name.Font(font);
            _stats.Font(font);
            _noSpells.Font(font);
            _plan.Font(font);
            _charging.Font(font);
            for (int i = 0; i < MaxSpells; i++)
            {
                _counts[i].Font(font);
            }

            _cycle.Reset();
            _readAt = double.MinValue;
            _seen = long.MinValue;
            _seenScale = -1;
            _iconsOf = null;
        }

        /// <inheritdoc />
        public void Tick(double realTime)
        {
            IHudWorld world = _context?.World;
            SpectatorTribeBar strip = Strip;
            bool can = Active && Director != null && Texts != null && Clock != null && strip != null && strip.Shown && world != null
                && world.HasMatch;
            TribeId tribe = TribeId.Neutral;
            if (can)
            {
                int n = 0;
                for (int i = 0; i < strip.Count; i++)
                {
                    if (!strip.CellAt(i).Defeated)
                    {
                        _candidates[n++] = strip.TribeAt(i);
                    }
                }

                tribe = _cycle.Update(Clock(), Director.State == DirectorState.Tour, new ReadOnlySpan<TribeId>(_candidates, 0, n));
            }
            else
            {
                _cycle.Update(0, false, ReadOnlySpan<TribeId>.Empty);
            }

            bool show = !tribe.IsNeutral;
            if (_rect.gameObject.activeSelf != show)
            {
                _rect.gameObject.SetActive(show);
                _readAt = double.MinValue;
            }

            if (!show)
            {
                return;
            }

            Place();
            if (tribe == _drawn && realTime - _readAt < RefreshSeconds)
            {
                return;
            }

            _readAt = realTime;
            _drawn = tribe;
            Fill(world, strip, tribe);
        }

        /// <inheritdoc />
        public void Unbind()
        {
            _context = null;
            _graphic.SetAtlas(null);
            _cycle.Reset();
            _rect.gameObject.SetActive(false);
        }

        /// <summary>Where spell icon <paramref name="index"/> goes on the card.</summary>
        public static RectInt SpellRect(int index) => new RectInt(6 + (index * (SpellSize + 4)), 34, SpellSize, SpellSize);

        private void Place()
        {
            HudScaler scale = _context.Scale;
            int version = scale != null ? scale.Version : 0;
            if (version == _seenScale)
            {
                return;
            }

            _seenScale = version;
            float panel = scale != null ? scale.PanelWidthPixels / Mathf.Max(0.01f, scale.Scale) : 0f;
            _rect.anchoredPosition = new Vector2(panel + Left, -Top);
        }

        private void Fill(IHudWorld world, SpectatorTribeBar strip, TribeId tribe)
        {
            SpectatorTribeBar.Cell cell = default;
            for (int i = 0; i < strip.Count; i++)
            {
                if (strip.TribeAt(i) == tribe)
                {
                    cell = strip.CellAt(i);
                }
            }

            ReadSpells(world, tribe);
            _name.Set(Texts.Tribe(tribe));
            string stats = Texts.Get(SpectatorTexts.CardStats);
            try
            {
                stats = string.Format(CultureInfo.InvariantCulture, stats, cell.Braves, cell.Soldiers, cell.Buildings, cell.Mana);
            }
            catch (FormatException)
            {
                // the text as it is
            }

            _stats.Set(stats);
            _noSpells.Set(Texts.Get(SpectatorTexts.CardNoSpells));
            _noSpells.Show(_spellCount == 0);
            AiPlan plan = default;
            bool planned = Plans != null && Plans.TryGetPlan(tribe, out plan);
            _plan.Set(planned ? Texts.Plan(in plan) : string.Empty);
            _charging.Set(planned ? Texts.Charging(in plan, world.View) : string.Empty);
            for (int i = 0; i < MaxSpells; i++)
            {
                bool on = i < _spellCount;
                if (on)
                {
                    _counts[i].Set(_shots[i]);
                }

                _counts[i].Show(on && _shots[i] > 1);
            }

            long print = tribe.Raw;
            for (int i = 0; i < _spellCount; i++)
            {
                print = (print * 131) + _spells[i] + 1;
            }

            if (print == _seen)
            {
                return;
            }

            _seen = print;
            _graphic.Begin();
            _graphic.AddFrame(HudPieces.PanelBlock, new RectInt(0, 0, Width, Height), half: true);
            _graphic.AddFrame(HudPieces.TribeBox(tribe.Raw), new RectInt(6, 5, SpectatorBarLayout.BoxWidth, SpectatorBarLayout.BoxHeight));
            for (int i = 0; i < _spellCount; i++)
            {
                _graphic.AddIcon(_icons[_spells[i]], SpellRect(i));
            }

            _graphic.Commit(true);
        }

        // The spells the tribe has shots of, in book order, up to MaxSpells.
        private void ReadSpells(IHudWorld world, TribeId tribe)
        {
            _spellCount = 0;
            ISpellBookView book = world.Spells;
            IReadOnlyList<SpellDefinition> definitions = world.View?.Definitions?.Source?.Spells;
            if (book == null || definitions == null)
            {
                return;
            }

            if (!ReferenceEquals(definitions, _iconsOf))
            {
                _iconsOf = definitions;
                _icons = new string[definitions.Count]; // once per definitions
                for (int s = 0; s < _icons.Length; s++)
                {
                    SpellDefinition spell = definitions[s];
                    string icon = string.IsNullOrEmpty(spell.Icon) ? spell.Id : spell.Icon;
                    _icons[s] = "icon-" + icon + "-available";
                }
            }

            int count = Math.Min(book.SpellCount, _icons.Length);
            for (int s = 0; s < count && _spellCount < MaxSpells; s++)
            {
                int shots = book.State(tribe, s).Shots;
                if (shots > 0)
                {
                    _spells[_spellCount] = s;
                    _shots[_spellCount] = shots;
                    _spellCount++;
                }
            }
        }
    }
}
