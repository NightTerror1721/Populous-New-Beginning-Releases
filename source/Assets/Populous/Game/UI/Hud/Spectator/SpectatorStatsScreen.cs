using System;
using System.Globalization;
using Populous.Core.Identity;
using Populous.Spectator;
using Populous.UI.Slots.Views;
using Populous.UI.Theme;
using TMPro;
using UnityEngine;

namespace Populous.UI.Hud.Spectator
{
    /// <summary>
    /// The spectator's stats screen (plan F19.7 P14, key Tab): every tribe's people over the match as lines, and a table
    /// of its numbers now (people, soldiers, buildings, mana, spells cast, kills, losses, converted). Centred over the 3D
    /// view; redrawn when a sample is taken or the texts change. It never changes the match.
    /// </summary>
    public sealed class SpectatorStatsScreen : IHudPresenter
    {
        /// <summary>Screen width.</summary>
        public const int Width = 420;

        /// <summary>Screen height.</summary>
        public const int Height = 262;

        /// <summary>The graph's rectangle.</summary>
        public static readonly RectInt GraphArea = new RectInt(10, 24, Width - 20, 110);

        /// <summary>Top of the table.</summary>
        public const int TableTop = 142;

        /// <summary>Height of a table row.</summary>
        public const int RowHeight = 12;

        /// <summary>Width of the tribe column (the others share the rest).</summary>
        public const int TribeColumn = 92;

        private static readonly Color32 TitleInk = new Color32(255, 227, 154, 255);
        private static readonly Color32 HeadInk = new Color32(255, 227, 154, 255);
        private static readonly Color32 CellInk = new Color32(255, 255, 255, 255);

        private readonly RectTransform _rect;
        private readonly SlotPageGraphic _graphic;
        private readonly HudLabel[] _cells = new HudLabel[(TribeId.MaxTribes + 1) * SpectatorTexts.StatsColumns];
        private readonly TribeId[] _tribes = new TribeId[TribeId.MaxTribes];
        private HudContext _context;
        private HudLabel _title;
        private int _count;
        private int _seenStats = -1;
        private int _seenText = -1;
        private int _seenScale = -1;
        private int _seenCount = -1;
        private int _seenCounters = -1;

        /// <summary>Builds the screen under <paramref name="layer"/> (hidden).</summary>
        public SpectatorStatsScreen(RectTransform layer)
        {
            var go = new GameObject("Spectator stats", typeof(RectTransform));
            go.transform.SetParent(layer, false);
            _rect = (RectTransform)go.transform;
            _rect.anchorMin = _rect.anchorMax = _rect.pivot = new Vector2(0f, 1f);
            _rect.sizeDelta = new Vector2(Width, Height);
            _graphic = go.AddComponent<SlotPageGraphic>();
            _graphic.raycastTarget = false;
            go.SetActive(false);
        }

        /// <summary>Tab (only while watching).</summary>
        public bool Active { get; set; }

        /// <summary>The match's numbers (null: hidden).</summary>
        public MatchStats Stats { get; set; }

        /// <summary>The texts.</summary>
        public SpectatorTexts Texts { get; set; }

        /// <summary>True in cinema mode (centred on the whole screen).</summary>
        public bool Cinema { get; set; }

        /// <summary>True when on screen.</summary>
        public bool Shown => _rect.gameObject.activeSelf;

        /// <summary>Tribes in the table.</summary>
        public int Rows => _count;

        /// <summary>Text of table cell (<paramref name="row"/> 0 = heads, <paramref name="column"/>) (tests).</summary>
        public string CellText(int row, int column)
        {
            int i = (row * SpectatorTexts.StatsColumns) + column;
            return (uint)i < (uint)_cells.Length && _cells[i] != null ? _cells[i].Text.text : null;
        }

        /// <summary>The title (tests).</summary>
        public string TitleText => _title?.Text.text;

        /// <summary>The screen's rectangle.</summary>
        public RectTransform Rect => _rect;

        /// <inheritdoc />
        public void Bind(HudContext context)
        {
            _context = context;
            _graphic.SetAtlas(context?.Atlas);
            if (_title == null)
            {
                _title = new HudLabel(_rect, "Title", 9f, TitleInk, TextAlignmentOptions.TopLeft);
                _title.Place(new RectInt(10, 6, Width - 20, 14));
            }

            _title.Font(context?.Theme != null ? context.Theme.Font : null);
            _seenStats = -1;
            _seenScale = -1;
        }

        /// <inheritdoc />
        public void Tick(double realTime)
        {
            IHudWorld world = _context?.World;
            bool show = Active && Stats != null && Texts != null && world != null && world.HasMatch;
            if (_rect.gameObject.activeSelf != show)
            {
                _rect.gameObject.SetActive(show);
                _seenStats = -1;
            }

            if (!show)
            {
                return;
            }

            Place();
            Collect(world);
            if (Stats.Version == _seenStats && Texts.Version == _seenText && _count == _seenCount && Stats.CounterVersion == _seenCounters)
            {
                return;
            }

            _seenCounters = Stats.CounterVersion; // casts, kills and conversions show at once, not at the next sample
            _seenStats = Stats.Version;
            _seenText = Texts.Version;
            _seenCount = _count;
            Draw();
        }

        /// <inheritdoc />
        public void Unbind()
        {
            _context = null;
            _graphic.SetAtlas(null);
            _rect.gameObject.SetActive(false);
        }

        /// <summary>Left x of table column <paramref name="column"/>.</summary>
        public static int ColumnX(int column) =>
            column == 0 ? 10 : 10 + TribeColumn + ((column - 1) * ((Width - 20 - TribeColumn) / (SpectatorTexts.StatsColumns - 1)));

        private void Collect(IHudWorld world)
        {
            ReadOnlySpan<TribeId> tribes = world.TribesInLevel;
            _count = 0;
            for (int i = 0; i < tribes.Length && _count < _tribes.Length; i++)
            {
                if (!tribes[i].IsNeutral)
                {
                    _tribes[_count++] = tribes[i];
                }
            }
        }

        private void Place()
        {
            HudScaler scale = _context.Scale;
            int scaleVersion = scale != null ? scale.Version : 0;
            int cinema = Cinema ? 1 : 0;
            int version = (scaleVersion * 2) + cinema;
            if (version == _seenScale)
            {
                return;
            }

            _seenScale = version;
            Vector2 screen = scale != null ? scale.VirtualSize : new Vector2(HudScaler.VirtualWidth, HudScaler.VirtualHeight);
            float panel = !Cinema && scale != null ? scale.PanelWidthPixels / Mathf.Max(0.01f, scale.Scale) : 0f;
            float top = Mathf.Max(0f, (screen.y - Height) / 2f);
            _rect.anchoredPosition = new Vector2(SpectatorBarLayout.Left(screen.x, panel, Width), -top);
        }

        private void Draw()
        {
            MatchStats stats = Stats;
            long now = stats.Count > 0 ? stats.TickAt(stats.Count - 1) : 0;
            _title.Set(SpectatorTexts.Format(Texts.Get(SpectatorTexts.StatsTitle), SpectatorTexts.Clock(now, stats.TicksPerSecond)));
            _graphic.Begin();
            _graphic.AddFrame(HudPieces.PanelBlock, new RectInt(0, 0, Width, Height), half: true);
            var tribes = new ReadOnlySpan<TribeId>(_tribes, 0, _count);
            SpectatorStatsGraph.Draw(_graphic, GraphArea, stats, tribes, Colour, ReadOnlySpan<long>.Empty);
            for (int r = 0; r < _count; r++)
            {
                RectInt box = new RectInt(ColumnX(0), TableTop + ((r + 1) * RowHeight) + 1, SpectatorBarLayout.BoxWidth, 9);
                _graphic.AddFrame(HudPieces.TribeBox(_tribes[r].Raw), box);
            }

            _graphic.Commit(true);
            TMP_FontAsset font = _context.Theme != null ? _context.Theme.Font : null;
            for (int c = 0; c < SpectatorTexts.StatsColumns; c++)
            {
                Cell(0, c, font, true, Texts.Get(SpectatorTexts.StatsHeads[c]), HeadInk);
            }

            for (int r = 0; r < TribeId.MaxTribes; r++)
            {
                bool on = r < _count;
                TribeSample s = on ? stats.Now(_tribes[r]) : default;
                for (int c = 0; c < SpectatorTexts.StatsColumns; c++)
                {
                    string text = string.Empty;
                    if (on)
                    {
                        text = c == 0 ? Texts.Tribe(_tribes[r]) : Value(in s, c).ToString(CultureInfo.InvariantCulture);
                    }

                    Cell(r + 1, c, font, on, text, CellInk);
                }
            }
        }

        private void Cell(int row, int column, TMP_FontAsset font, bool on, string text, Color32 ink)
        {
            ref HudLabel label = ref _cells[(row * SpectatorTexts.StatsColumns) + column];
            if (label == null)
            {
                if (!on)
                {
                    return;
                }

                int x = ColumnX(column) + (column == 0 ? SpectatorBarLayout.BoxWidth + 4 : 0);
                int width = column == 0 ? TribeColumn - SpectatorBarLayout.BoxWidth - 6 : ColumnX(2) - ColumnX(1) - 2;
                label = new HudLabel(_rect, "Cell", 7f, ink, TextAlignmentOptions.TopLeft);
                label.Place(new RectInt(x, TableTop + (row * RowHeight), width, RowHeight));
            }

            label.Font(font);
            label.Set(text);
            label.Show(on);
        }

        private static int Value(in TribeSample s, int column)
        {
            switch (column)
            {
                case 1: return s.People;
                case 2: return s.Soldiers;
                case 3: return s.Buildings;
                case 4: return s.Mana;
                case 5: return s.Spells;
                case 6: return s.Kills;
                case 7: return s.Losses;
                default: return s.Converts;
            }
        }

        private Color32 Colour(TribeId tribe) => HudTribeColours.Ui(_context?.Tribes, tribe);
    }
}
