using System;
using System.Globalization;
using Populous.Core.Identity;
using Populous.Data.Spectator;
using Populous.Spectator;
using Populous.UI.Slots.Views;
using Populous.UI.Theme;
using TMPro;
using UnityEngine;

namespace Populous.UI.Hud.Spectator
{
    /// <summary>
    /// The spectator's end summary (plan F19.7 P14): once a watched match ends, the winner and the match time, the people
    /// graph with the top moments marked on it, the top <see cref="MomentRows"/> moments with their time, and the awards
    /// (most kills, most spells, most converted). Shown until the end screen opens. It never changes the match.
    /// </summary>
    public sealed class SpectatorSummary : IHudPresenter
    {
        /// <summary>Summary width.</summary>
        public const int Width = 420;

        /// <summary>Summary height.</summary>
        public const int Height = 250;

        /// <summary>Moments listed.</summary>
        public const int MomentRows = 6;

        /// <summary>The graph's rectangle.</summary>
        public static readonly RectInt GraphArea = new RectInt(10, 26, Width - 20, 84);

        private const int MomentsTop = 116;
        private const int AwardsTop = 206;
        private const int LineHeight = 11;

        private static readonly Color32 TitleInk = new Color32(255, 227, 154, 255);
        private static readonly Color32 TextInk = new Color32(255, 255, 255, 255);
        private static readonly Color32 TimeInk = new Color32(190, 210, 255, 255);

        private readonly RectTransform _rect;
        private readonly SlotPageGraphic _graphic;
        private readonly TribeId[] _tribes = new TribeId[TribeId.MaxTribes];
        private readonly Highlight[] _moments = new Highlight[Highlights.Capacity];
        private readonly long[] _marks = new long[Highlights.Capacity];
        private readonly HudLabel[] _times = new HudLabel[MomentRows];
        private readonly HudLabel[] _lines = new HudLabel[MomentRows];
        private readonly HudLabel[] _awards = new HudLabel[SpectatorTexts.Awards.Length];
        private HudContext _context;
        private HudLabel _title;
        private HudLabel _heading;
        private int _count;
        private int _shownMoments;
        private long _seen = long.MinValue;
        private int _seenScale = -1;

        /// <summary>Builds the summary under <paramref name="layer"/> (hidden).</summary>
        public SpectatorSummary(RectTransform layer)
        {
            var go = new GameObject("Spectator summary", typeof(RectTransform));
            go.transform.SetParent(layer, false);
            _rect = (RectTransform)go.transform;
            _rect.anchorMin = _rect.anchorMax = _rect.pivot = new Vector2(0f, 1f);
            _rect.sizeDelta = new Vector2(Width, Height);
            _graphic = go.AddComponent<SlotPageGraphic>();
            _graphic.raycastTarget = false;
            go.SetActive(false);
        }

        /// <summary>The watched match ended (and the end screen is not open).</summary>
        public bool Active { get; set; }

        /// <summary>The match's numbers.</summary>
        public MatchStats Stats { get; set; }

        /// <summary>The match's top moments.</summary>
        public Highlights Highlights { get; set; }

        /// <summary>The catalog (kind ids for the moment lines).</summary>
        public SpectatorCatalog Catalog { get; set; }

        /// <summary>The texts.</summary>
        public SpectatorTexts Texts { get; set; }

        /// <summary>True in cinema mode (centred on the whole screen).</summary>
        public bool Cinema { get; set; }

        /// <summary>True when on screen.</summary>
        public bool Shown => _rect.gameObject.activeSelf;

        /// <summary>The title (tests).</summary>
        public string TitleText => _title?.Text.text;

        /// <summary>Moments listed now.</summary>
        public int MomentCount => _shownMoments;

        /// <summary>Text of moment line <paramref name="index"/> (tests).</summary>
        public string MomentText(int index) => (uint)index < (uint)_shownMoments ? _lines[index].Text.text : null;

        /// <summary>Text of award line <paramref name="index"/> (tests).</summary>
        public string AwardText(int index) => (uint)index < (uint)_awards.Length && _awards[index] != null ? _awards[index].Text.text : null;

        /// <summary>The summary's rectangle.</summary>
        public RectTransform Rect => _rect;

        /// <inheritdoc />
        public void Bind(HudContext context)
        {
            _context = context;
            _graphic.SetAtlas(context?.Atlas);
            if (_title == null)
            {
                _title = Label("Title", 10f, TitleInk, new RectInt(10, 6, Width - 20, 16));
                _heading = Label("Moments", 8f, TitleInk, new RectInt(10, MomentsTop, Width - 20, LineHeight));
                for (int i = 0; i < MomentRows; i++)
                {
                    int y = MomentsTop + ((i + 1) * LineHeight) + 1;
                    _times[i] = Label("Time", 7f, TimeInk, new RectInt(14, y, 40, LineHeight));
                    _lines[i] = Label("Moment", 7f, TextInk, new RectInt(56, y, Width - 66, LineHeight));
                }

                for (int i = 0; i < _awards.Length; i++)
                {
                    _awards[i] = Label("Award", 7f, TextInk, new RectInt(10, AwardsTop + (i * LineHeight), Width - 20, LineHeight));
                }
            }

            TMP_FontAsset font = context?.Theme != null ? context.Theme.Font : null;
            _title.Font(font);
            _heading.Font(font);
            for (int i = 0; i < MomentRows; i++)
            {
                _times[i].Font(font);
                _lines[i].Font(font);
            }

            for (int i = 0; i < _awards.Length; i++)
            {
                _awards[i].Font(font);
            }

            _seen = long.MinValue;
            _seenScale = -1;
        }

        /// <inheritdoc />
        public void Tick(double realTime)
        {
            IHudWorld world = _context?.World;
            bool show = Active && Stats != null && Highlights != null && Texts != null && world != null && world.HasMatch;
            if (_rect.gameObject.activeSelf != show)
            {
                _rect.gameObject.SetActive(show);
                _seen = long.MinValue;
            }

            if (!show)
            {
                return;
            }

            Place();
            long print = Stats.Version;
            print = (print * 1000003) + Highlights.Version;
            print = (print * 1009) + Texts.Version;
            print = (print * 11) + Stats.Winner.Raw;
            print = (print * 1000003) + Stats.CounterVersion;
            if (print == _seen)
            {
                return;
            }

            _seen = print;
            Collect(world);
            Draw(world);
        }

        /// <inheritdoc />
        public void Unbind()
        {
            _context = null;
            _graphic.SetAtlas(null);
            _rect.gameObject.SetActive(false);
        }

        private HudLabel Label(string name, float size, Color32 ink, RectInt at)
        {
            var label = new HudLabel(_rect, name, size, ink, TextAlignmentOptions.TopLeft);
            label.Place(at);
            return label;
        }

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

        private void Draw(IHudWorld world)
        {
            MatchStats stats = Stats;
            long end = stats.WonTick;
            if (end < 0)
            {
                end = stats.Count > 0 ? stats.TickAt(stats.Count - 1) : 0;
            }

            string time = SpectatorTexts.Clock(end, stats.TicksPerSecond);
            _title.Set(stats.Winner.IsNeutral
                ? SpectatorTexts.Format(Texts.Get(SpectatorTexts.SummaryOver), time)
                : SpectatorTexts.Format(Texts.Get(SpectatorTexts.SummaryWon), Texts.Tribe(stats.Winner), time));
            _heading.Set(Texts.Get(SpectatorTexts.SummaryMoments));

            int moments = Highlights.CopySorted(_moments);
            for (int i = 0; i < moments; i++)
            {
                _marks[i] = _moments[i].Tick;
            }

            _graphic.Begin();
            _graphic.AddFrame(HudPieces.PanelBlock, new RectInt(0, 0, Width, Height), half: true);
            SpectatorStatsGraph.Draw(_graphic, GraphArea, stats, new ReadOnlySpan<TribeId>(_tribes, 0, _count), Colour,
                new ReadOnlySpan<long>(_marks, 0, moments));
            _graphic.Commit(true);

            _shownMoments = Math.Min(MomentRows, moments);
            for (int i = 0; i < MomentRows; i++)
            {
                bool on = i < _shownMoments;
                _times[i].Show(on);
                _lines[i].Show(on);
                if (!on)
                {
                    continue;
                }

                ref readonly Highlight h = ref _moments[i];
                _times[i].Set(SpectatorTexts.Clock(h.Tick, stats.TicksPerSecond));
                var line = new SpectatorLogEntry(h.Hotspot, h.Kind, h.Tribe, h.Other, h.Detail, h.At, h.Hotspot, 0);
                _lines[i].Set(Texts.Line(in line, Catalog, world.View));
            }

            for (int a = 0; a < _awards.Length; a++)
            {
                Award(a);
            }
        }

        // Award a: the tribe with the most kills / spells / converted (none when nobody has any).
        private void Award(int a)
        {
            TribeId best = TribeId.Neutral;
            int most = 0;
            for (int t = 0; t < _count; t++)
            {
                TribeSample s = Stats.Now(_tribes[t]);
                int value = s.Converts;
                if (a == 0)
                {
                    value = s.Kills;
                }
                else if (a == 1)
                {
                    value = s.Spells;
                }
                if (value > most)
                {
                    most = value;
                    best = _tribes[t];
                }
            }

            _awards[a].Show(!best.IsNeutral);
            if (!best.IsNeutral)
            {
                _awards[a].Set(SpectatorTexts.Format(Texts.Get(SpectatorTexts.Awards[a]), Texts.Tribe(best), most.ToString(CultureInfo.InvariantCulture)));
            }
        }

        private Color32 Colour(TribeId tribe) => HudTribeColours.Ui(_context?.Tribes, tribe);
    }
}
