using System;
using System.Globalization;
using Populous.Core.Identity;
using Populous.UI.Hud.Spectator;
using Populous.UI.Slots.Views;
using Populous.UI.Text;
using Populous.UI.Theme;
using TMPro;
using UnityEngine;

namespace Populous.UI.Hud
{
    /// <summary>
    /// The level status panel (key S, action 0x63 TOGGLE_LEVEL_STATISTICS): the level's name, the player, how the level goes,
    /// the time taken, the ten counters of the local (or watched) tribe and a box for everything the level gives for good, with
    /// its icon once found and "?" until then. In the middle of the 3D view; the game goes on under it.
    /// </summary>
    public sealed class LevelStatusPanel : IHudPresenter
    {
        /// <summary>Panel width.</summary>
        public const int Width = 236;

        /// <summary>Space inside the frame.</summary>
        public const int Margin = 12;

        /// <summary>Height of a line.</summary>
        public const int Line = 11;

        /// <summary>Space before a group of rows.</summary>
        public const int Gap = 5;

        /// <summary>Left x of the values.</summary>
        public const int ValueX = 170;

        /// <summary>A find's box.</summary>
        public const int Box = 24;

        /// <summary>Most boxes drawn.</summary>
        public const int MaxBoxes = 40;

        private const int HeadLines = 3;
        private const double BlinksPerSecond = 4d;
        private static readonly Color32 HeadInk = new Color32(255, 227, 154, 255);
        private static readonly Color32 Ink = new Color32(255, 255, 255, 255);

        private readonly RectTransform _rect;
        private readonly SlotPageGraphic _graphic;
        private readonly ITextSource _text;
        private readonly HudLabel[] _heads = new HudLabel[HeadLines];
        private readonly HudLabel[] _names = new HudLabel[LevelStatusRows.Count + 1];
        private readonly HudLabel[] _values = new HudLabel[LevelStatusRows.Count + 1];
        private readonly string[] _icons = new string[MaxBoxes];
        private HudContext _context;
        private int _height;
        private int _seenVersion = -1;
        private int _seenText = -1;
        private int _seenScale = -1;
        private int _seenTribe = -1;
        private int _seenResult;
        private long _seenSeconds = -1;

        /// <summary>Builds the panel under <paramref name="layer"/> (hidden).</summary>
        public LevelStatusPanel(RectTransform layer, ITextSource text)
        {
            _text = text ?? throw new ArgumentNullException(nameof(text));
            var go = new GameObject("Level status", typeof(RectTransform));
            go.transform.SetParent(layer, false);
            _rect = (RectTransform)go.transform;
            _rect.anchorMin = _rect.anchorMax = _rect.pivot = new Vector2(0f, 1f);
            _graphic = go.AddComponent<SlotPageGraphic>();
            _graphic.raycastTarget = false;
            go.SetActive(false);
        }

        /// <summary>The panel is wanted (S).</summary>
        public bool Active { get; set; }

        /// <summary>What it shows (null: hidden).</summary>
        public ILevelStatus Status { get; set; }

        /// <summary>True when on screen.</summary>
        public bool Shown => _rect.gameObject.activeSelf;

        /// <summary>The panel's rectangle.</summary>
        public RectTransform Rect => _rect;

        /// <summary>Text of head line <paramref name="line"/> (tests).</summary>
        public string HeadText(int line) => _heads[line]?.Text.text;

        /// <summary>Value of row <paramref name="row"/>, or of the time with −1 (tests).</summary>
        public string ValueText(int row) => _values[row + 1]?.Text.text;

        /// <summary>Height of the panel with <paramref name="finds"/> boxes.</summary>
        public static int HeightFor(int finds)
        {
            int height = (2 * Margin) + ((HeadLines + 1 + LevelStatusRows.Count) * Line) + Gap;
            for (int r = 0; r < LevelStatusRows.Count; r++)
            {
                height += LevelStatusRows.GapBefore(r) ? Gap : 0;
            }

            int perRow = (Width - (2 * Margin)) / Box;
            int rows = (Math.Min(finds, MaxBoxes) + perRow - 1) / perRow;
            return height + (rows > 0 ? Gap + (rows * Box) : 0);
        }

        /// <inheritdoc />
        public void Bind(HudContext context)
        {
            _context = context;
            _graphic.SetAtlas(context?.Atlas);
            TMP_FontAsset font = context?.Theme != null ? context.Theme.Font : null;
            if (_heads[0] == null)
            {
                Build();
            }

            for (int i = 0; i < _heads.Length; i++)
            {
                _heads[i].Font(font);
            }

            for (int i = 0; i < _names.Length; i++)
            {
                _names[i].Font(font);
                _values[i].Font(font);
            }

            _seenVersion = -1;
            _seenScale = -1;
        }

        /// <inheritdoc />
        public void Tick(double realTime)
        {
            IHudWorld world = _context?.World;
            bool show = Active && Status != null && world != null && world.HasMatch;
            if (_rect.gameObject.activeSelf != show)
            {
                _rect.gameObject.SetActive(show);
                _seenVersion = -1;
            }

            if (!show)
            {
                return;
            }

            TribeId tribe = world.LocalTribe;
            bool same = Status.Version == _seenVersion && _text.Version == _seenText && tribe.Raw == _seenTribe && Status.Result == _seenResult;
            if (!same)
            {
                _seenVersion = Status.Version;
                _seenText = _text.Version;
                _seenTribe = tribe.Raw;
                _seenResult = Status.Result;
                Draw(tribe);
            }

            if (Status.Seconds != _seenSeconds || !same)
            {
                _seenSeconds = Status.Seconds;
                _values[0].Set(LevelStatusRows.Clock(_seenSeconds));
            }

            _heads[HeadLines - 1].Show(Status.Result == 0 || ((long)(realTime * BlinksPerSecond) & 1) == 0); // after the end it blinks
            Place();
        }

        /// <inheritdoc />
        public void Unbind()
        {
            _context = null;
            _graphic.SetAtlas(null);
            _rect.gameObject.SetActive(false);
        }

        private void Build()
        {
            int y = Margin;
            for (int i = 0; i < _heads.Length; i++, y += Line)
            {
                _heads[i] = new HudLabel(_rect, "Head", 8f, HeadInk, TextAlignmentOptions.Top);
                _heads[i].Place(new RectInt(Margin, y, Width - (2 * Margin), Line));
            }

            y += Gap;
            for (int i = 0; i < _names.Length; i++, y += Line)
            {
                y += i > 0 && LevelStatusRows.GapBefore(i - 1) ? Gap : 0;
                _names[i] = new HudLabel(_rect, "Name", 8f, Ink, TextAlignmentOptions.TopLeft);
                _names[i].Place(new RectInt(Margin, y, ValueX - Margin - 2, Line));
                _values[i] = new HudLabel(_rect, "Value", 8f, Ink, TextAlignmentOptions.TopLeft);
                _values[i].Place(new RectInt(ValueX, y, Width - ValueX - Margin, Line));
            }
        }

        private void Draw(TribeId tribe)
        {
            _heads[0].Set(Status.LevelName ?? string.Empty);
            _heads[1].Set(LevelStatusRows.Player(_text, tribe));
            _heads[2].Set(LevelStatusRows.Status(_text, Status.Result));
            _names[0].Set(LevelStatusRows.TimeName(_text));
            for (int r = 0; r < LevelStatusRows.Count; r++)
            {
                _names[r + 1].Set(LevelStatusRows.Name(_text, r));
                _values[r + 1].Set(Status.Count(tribe, r).ToString(CultureInfo.InvariantCulture));
            }

            int finds = Math.Min(Status.Finds, MaxBoxes);
            _height = HeightFor(finds);
            _seenScale = -1;
            _rect.sizeDelta = new Vector2(Width, _height);
            _graphic.Begin();
            _graphic.AddFrame(HudPieces.PanelBlock, new RectInt(0, 0, Width, _height), half: true);
            int found = finds > 0 ? Status.Found(tribe, _icons) : 0;
            int perRow = (Width - (2 * Margin)) / Box;
            int top = _height - Margin - ((finds + perRow - 1) / perRow * Box);
            for (int i = 0; i < finds; i++)
            {
                var box = new RectInt(Margin + (i % perRow * Box), top + (i / perRow * Box), Box - 2, Box - 2);
                _graphic.AddFrame(HudPieces.SlotFrame, box, half: true);
                string icon = i < found ? _icons[i] : HudPieces.Question;
                if (_context.Atlas == null || icon == null)
                {
                    continue;
                }

                Vector2 size = _context.Atlas.SizeOf(icon);
                float fit = Mathf.Min(1f, (Box - 6) / Mathf.Max(1f, Mathf.Max(size.x, size.y)));
                int w = Mathf.RoundToInt(size.x * fit);
                int h = Mathf.RoundToInt(size.y * fit);
                _graphic.AddIcon(icon, new RectInt(box.x + ((box.width - w) / 2), box.y + ((box.height - h) / 2), w, h));
            }

            _graphic.Commit(true);
        }

        private void Place()
        {
            HudScaler scale = _context.Scale;
            int version = scale != null ? scale.Version : 0;
            if (version == _seenScale)
            {
                return;
            }

            _seenScale = version;
            Vector2 screen = scale != null ? scale.VirtualSize : new Vector2(HudScaler.VirtualWidth, HudScaler.VirtualHeight);
            float panel = scale != null ? scale.PanelWidthPixels / Mathf.Max(0.01f, scale.Scale) : 0f;
            _rect.anchoredPosition = new Vector2(SpectatorBarLayout.Left(screen.x, panel, Width), -Mathf.Max(0f, (screen.y - _height) / 2f));
        }
    }
}
