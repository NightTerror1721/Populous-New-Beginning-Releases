using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Data.Definitions;
using Populous.Data.Ui;
using Populous.Simulation;
using Populous.Simulation.Entities;
using Populous.Simulation.Tribes;
using Populous.UI.Hud.Ports;
using Populous.UI.Slots;
using Populous.UI.Slots.Views;
using Populous.UI.Text;
using Populous.UI.Theme;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using EntityId = Populous.Core.Identity.EntityId;

namespace Populous.UI.Hud.Panel
{
    /// <summary>
    /// The side panel (plan F13.4): tabs and the pages of <c>hud.json</c> (one <see cref="SlotPagePresenter"/> each), the
    /// header (shaman, health, query, commandee toggle), the totals row (total + housing bar, one count per follower type)
    /// and the charge-rate bar, all drawn in one <see cref="SlotPageGraphic"/> on the live canvas with pooled labels. Redrawn
    /// only when the economy, census, page, pointer or scale changed. Presses go to <see cref="ISlotActions"/> as
    /// <c>"shaman"</c>, <c>"follower-type"</c> (item = unit definition) or the page's source. Insert cycles the pages.
    /// </summary>
    public sealed class SidePanelPresenter : IHudPresenter
    {
        /// <summary>Press source of the shaman portrait.</summary>
        public const string ShamanSource = "shaman";

        /// <summary>Press source of the totals row's per-type counts (item = unit definition index).</summary>
        public const string TypeSource = "follower-type";

        /// <summary>Press source of the totals row's total cell (every follower type).</summary>
        public const string TotalSource = "follower-total";

        /// <summary>The shaman box's frame width: 9-slice 713–721 (4 px border) drawn at half size (Krampus: half as
        /// thick).</summary>
        public const int ShamanFrame = 2;

        private const int MaxCounts = 8;

        private static readonly Color32 Back = new Color32(0x4a, 0x2a, 0x08, 255);
        private static readonly Color32 BackHover = new Color32(0x6b, 0x47, 0x1f, 255);
        private static readonly Color32 ShamanBack = new Color32(0x0b, 0x0f, 0x0b, 255);
        private static readonly Color32 ShamanBackHeld = new Color32(0xff, 0xff, 0xff, 255);
        private static readonly Color32 ShamanBackFight = new Color32(0x7f, 0x07, 0x07, 255);
        private static readonly Color32 HousingBack = new Color32(0xff, 0xff, 0xff, 255);
        private static readonly Color32 HousingFill = new Color32(0x2f, 0xab, 0x63, 255);
        private static readonly Color32 HousingFull = new Color32(0xff, 0x25, 0x00, 255);
        private static readonly Color32 HealthFill = new Color32(0xe7, 0xe7, 0xe7, 255);
        // Below 200/256 of the width pal0-0 0x82 filled / 0xaf empty, beyond it (green) 0xe7 / 0xe1; the back slot = pal0-0
        // 0xac.
        private static readonly Color32 RateBack = new Color32(0x0b, 0x0f, 0x0b, 255);
        private static readonly Color32 LowFilled = new Color32(0xff, 0xff, 0xff, 255);
        private static readonly Color32 LowEmpty = new Color32(0x2f, 0x33, 0x2f, 255);
        private static readonly Color32 ZoneFilled = new Color32(0x93, 0xf3, 0xcb, 255);
        private static readonly Color32 ZoneEmpty = new Color32(0x0f, 0x47, 0x2b, 255);

        // The shaman's feet above the portrait box's inner bottom.
        private const int PortraitFeet = 1;

        // UI shader that drops translucent texels (the people sheets' shadows), Resources-included.
        private const string PortraitShader = "Populous/UI/Cutout";
        private static readonly int MaskTexId = Shader.PropertyToID("_MaskTex");
        private static readonly int TribePropertyId = Shader.PropertyToID("_Tribe");

        // Rows under the housing bar for the total's count.
        private const int CountBand = 10;

        private static readonly string[] ToggleIcons = { "toggle-world", "toggle-world-lit", "toggle-screen", "toggle-screen-lit" };

        private readonly HudLayout _layout;
        private readonly ISlotActions _actions;
        private readonly List<SlotPagePresenter> _pages = new List<SlotPagePresenter>();
        private readonly SlotPageGraphic _graphic;
        private readonly SlotPageInput _input;
        private readonly RectTransform _rect;
        private readonly Image _portrait;
        private Sprite _portraitShown;
        private Texture _portraitMask;
        private int _portraitTribe = -1;
        private readonly TextMeshProUGUI[] _labels = new TextMeshProUGUI[MaxCounts + 1];
        private readonly DefinitionIndex[] _countTypes = new DefinitionIndex[MaxCounts];
        private readonly int[] _countColumns = new int[MaxCounts];
        private readonly string[][] _countIcons = new string[MaxCounts][];
        private readonly List<string[]> _tabIcons = new List<string[]>();
        private int[] _order = Array.Empty<int>();
        private HudContext _context;
        private FollowerRadius _local;
        private int _current = -1;
        private int _countShown;
        private long _seenEconomy = -1;
        private long _seenCensus = -1;
        private int _seenScale = -1;
        private int _seenHover = -2;
        private int _seenHeld = -2;
        private int _seenPage = -2;
        private int _seenBlink = -1;
        private bool _seenFighting;
        private int _seenFightBlink;
        private int _seenIncome = -1;
        private int _seenHealth = -1;
        private readonly TribeId[] _rivals = new TribeId[TribeBoxLayout.MaxBoxes];
        private int _rivalCount = -1; // -1: not taken for this bind yet

        /// <summary>
        /// A panel for <paramref name="layout"/>: the pages under <paramref name="slots"/> (slots canvas), the rest under
        /// <paramref name="live"/>. Pages whose source is not in <paramref name="sources"/> are skipped.
        /// </summary>
        public SidePanelPresenter(RectTransform slots, RectTransform live, HudLayout layout, SlotSourceRegistry sources, ISlotActions actions)
        {
            _layout = layout ?? throw new ArgumentNullException(nameof(layout));
            _actions = actions;
            foreach (HudPageLayout page in layout.Pages)
            {
                ISlotSource source = sources?.Get(page.Source);
                if (source != null)
                {
                    _pages.Add(new SlotPagePresenter(slots, page, source, actions, PanelBackground.PageTop, layout.PanelWidth, layout.PagerWidth));
                    _tabIcons.Add(new[] { "tab-" + page.Id, "tab-" + page.Id + "-lit" }); // [P] icon names follow the base page ids
                }
            }

            var go = new GameObject("Side panel", typeof(RectTransform));
            go.transform.SetParent(live, false);
            _rect = (RectTransform)go.transform;
            _rect.anchorMin = new Vector2(0f, 1f);
            _rect.anchorMax = new Vector2(0f, 1f);
            _rect.pivot = new Vector2(0f, 1f);
            _rect.anchoredPosition = Vector2.zero;
            _rect.sizeDelta = new Vector2(layout.PanelWidth, PanelBackground.PageTop);
            _graphic = go.AddComponent<SlotPageGraphic>();
            _graphic.raycastTarget = true;
            _input = go.AddComponent<SlotPageInput>();
            _portrait = CreatePortrait(_rect);
            Show(Math.Max(0, IndexOf(layout.StartPage)));
        }

        /// <summary>Pages built.</summary>
        public IReadOnlyList<SlotPagePresenter> Pages => _pages;

        /// <summary>The page shown.</summary>
        public int Current => _current;

        /// <summary>Whether the counts and the followers page cover only the people near the view (the commandee toggle).</summary>
        public bool LocalCounts { get; private set; }

        /// <summary>The graphic (tests).</summary>
        public SlotPageGraphic Graphic => _graphic;

        /// <summary>Where the shaman portrait's sprite comes from (set by the composition root); null shows an empty box.</summary>
        public IPortraitPort Portraits { get; set; }

        /// <summary>The sprite the shaman portrait shows, or null (tests).</summary>
        public Sprite PortraitShown => _portraitShown;

        /// <summary>Shows page <paramref name="index"/> (wraps).</summary>
        public void Show(int index)
        {
            if (_pages.Count == 0)
            {
                return;
            }

            _current = ((index % _pages.Count) + _pages.Count) % _pages.Count;
            for (int i = 0; i < _pages.Count; i++)
            {
                _pages[i].Visible = i == _current;
            }
        }

        /// <summary>Shows the page with id <paramref name="id"/> (a level script's <c>TURN_PANEL_ON</c>); false when none.</summary>
        public bool Show(string id)
        {
            int index = IndexOf(id);
            if (index >= 0)
            {
                Show(index);
            }

            return index >= 0;
        }

        /// <summary>Centre of the shaman icon (widget 0x29 of the original's list) in virtual pixels from the panel's
        /// top-left.</summary>
        public static Vector2Int ShamanCentre => Centre(SidePanelLayout.Shaman);

        /// <summary>
        /// Centre of <paramref name="tribe"/>'s colour box (the original widgets 0x22 …: one per other tribe in play, in tribe
        /// order) in virtual pixels from the panel's top-left; false for the local tribe or one not shown.
        /// </summary>
        public bool TryTribeIconCentre(TribeId tribe, out Vector2Int centre)
        {
            centre = default;
            IHudWorld world = _context?.World;
            if (world == null || !world.HasMatch)
            {
                return false;
            }

            int count = Rivals(world);
            for (int box = 0; box < count; box++)
            {
                if (_rivals[box] == tribe)
                {
                    centre = Centre(TribeBoxLayout.Slot(count, box));
                    return true;
                }
            }

            return false;
        }

        /// <summary>The slot source of page <paramref name="pageId"/>, or null.</summary>
        public ISlotSource SourceOf(string pageId)
        {
            int index = IndexOf(pageId);
            return index >= 0 ? _pages[index].Source : null;
        }

        /// <summary>
        /// Centre of item <paramref name="item"/> of page <paramref name="pageId"/> in virtual pixels from the panel's top-left,
        /// turning that page to the item (it is shown when the page is); false when the page or item is not there.
        /// </summary>
        public bool TryItemCentre(string pageId, int item, out Vector2Int centre)
        {
            centre = default;
            int index = IndexOf(pageId);
            return index >= 0 && _pages[index].TryItemCentre(item, out centre);
        }

        // The other tribes of the level by id, taken once per bind (the level's start: the layout never changes after).
        private int Rivals(IHudWorld world)
        {
            if (_rivalCount >= 0)
            {
                return _rivalCount;
            }

            _rivalCount = 0;
            ReadOnlySpan<TribeId> tribes = world.TribesInLevel;
            for (int raw = 1; raw <= TribeId.MaxTribes && _rivalCount < _rivals.Length; raw++)
            {
                TribeId tribe = TribeId.FromRaw(raw);
                if (tribe != world.LocalTribe && Contains(tribes, tribe))
                {
                    _rivals[_rivalCount++] = tribe;
                }
            }

            return _rivalCount;
        }

        private static bool Contains(ReadOnlySpan<TribeId> tribes, TribeId tribe)
        {
            for (int i = 0; i < tribes.Length; i++)
            {
                if (tribes[i] == tribe)
                {
                    return true;
                }
            }

            return false;
        }

        private static Vector2Int Centre(RectInt r) => new Vector2Int(r.x + (r.width / 2), r.y + (r.height / 2));

        /// <summary>Counts and follower selections near the view point only, or the whole world.</summary>
        public void SetLocal(bool local)
        {
            LocalCounts = local;
            if (_context?.World == null)
            {
                return;
            }

            _context.World.LocalArea = local ? _local : null;
        }

        /// <inheritdoc/>
        public void Bind(HudContext context)
        {
            _context = context;
            _input.Keys = context?.Keys;
            _graphic.SetAtlas(context?.Atlas);
            _graphic.SetBarColour(HudTribeColours.Ui(context?.Tribes, context?.World != null ? context.World.LocalTribe : TribeId.FromRaw(1)));
            IWorldView view = context?.World?.View;
            _local = view != null ? new FollowerRadius(view.Map.Metrics, default) : null;
            SetLocal(LocalCounts);
            for (int i = 0; i < _pages.Count; i++)
            {
                _pages[i].Bind(context);
            }

            _seenEconomy = -1;
            _rivalCount = -1;
        }

        /// <inheritdoc/>
        public void Tick(double realTime)
        {
            if (_context?.World == null || !_context.World.HasMatch)
            {
                return;
            }

            if (LocalCounts && _local != null && _context.Camera != null)
            {
                _local.MoveTo(_context.World.View.Map.Metrics.CellCenter(_context.Camera.Centre));
            }

            HandleKeys();
            HandleInput();
            for (int i = 0; i < _pages.Count; i++)
            {
                _pages[i].Tick(realTime);
            }

            Draw(realTime);
            UpdatePortrait();
        }

        /// <inheritdoc/>
        public void Unbind()
        {
            for (int i = 0; i < _pages.Count; i++)
            {
                _pages[i].Unbind();
            }

            if (_context?.World != null)
            {
                _context.World.LocalArea = null;
            }

            _context = null;
            _rivalCount = -1;
            ShowPortrait(null);
            _graphic.Begin();
            _graphic.Commit(true);
            ShowLives(-1);
            _seenLives = -2;
            for (int i = 0; i < _labels.Length; i++)
            {
                if (_labels[i] != null)
                {
                    _labels[i].gameObject.SetActive(false);
                }
            }
        }

        private int IndexOf(string id)
        {
            for (int i = 0; i < _pages.Count; i++)
            {
                if (_pages[i].Page.Id == id)
                {
                    return i;
                }
            }

            return -1;
        }

        private void HandleKeys()
        {
            IHudKeys keys = _context?.Keys;
            if (keys == null)
            {
                return;
            }

            if (keys.NextPanelPagePressed && _pages.Count > 1)
            {
                Show(_current + 1);
                PageTurned();
                return;
            }

            int page = IndexOf(keys.PanelPagePressed);
            if (page >= 0 && page != _current)
            {
                Show(page);
                PageTurned();
            }
        }

        private void HandleInput()
        {
            if (!_input.Take(out Vector2Int point, out SlotAction action, out _) || action == SlotAction.None)
            {
                return;
            }

            // A tab (type 5): the left button only, and only when it is not the shown one.
            int tab = TabAt(point);
            if (tab >= 0)
            {
                if ((action & SlotAction.Primary) != 0 && tab != _current)
                {
                    Show(tab);
                    PageTurned();
                }

                return;
            }

            // The commandee toggle (type 3, left only): to on-screen followers 0x6e, back to all 0x6f.
            if (SidePanelLayout.Toggle.Contains(point))
            {
                if ((action & SlotAction.Primary) != 0)
                {
                    SetLocal(!LocalCounts);
                    _context?.Sounds.Play(LocalCounts ? Populous.Data.Audio.UiSound.LocalCountsOn : Populous.Data.Audio.UiSound.LocalCountsOff);
                    _seenEconomy = -1;
                }

                return;
            }

            if (SidePanelLayout.Shaman.Contains(point))
            {
                _actions?.Press(ShamanSource, 0, action);
                return;
            }

            if (SidePanelLayout.Totals.Contains(point))
            {
                _actions?.Press(TotalSource, 0, action);
                return;
            }

            for (int c = 0; c < _countShown; c++)
            {
                if (CountRect(c).Contains(point))
                {
                    _actions?.Press(TypeSource, _countTypes[c].Value, action);
                    return;
                }
            }
        }

        private void PageTurned() => _context?.Sounds.Play(Populous.Data.Audio.UiSound.OpenWindow);

        private int TabAt(Vector2Int point)
        {
            for (int i = 0; i < _pages.Count; i++)
            {
                if (TabRect(i).Contains(point))
                {
                    return i;
                }
            }

            return -1;
        }

        private RectInt TabRect(int i) => new RectInt(i * SidePanelLayout.TabPitch, _layout.TabY, _layout.TabWidth, _layout.TabHeight);

        private static RectInt CountRect(int c) =>
            new RectInt(SidePanelLayout.Count.x + (c * SidePanelLayout.CountPitch), SidePanelLayout.Count.y, SidePanelLayout.Count.width,
                SidePanelLayout.Count.height);

        private void Draw(double realTime)
        {
            IHudWorld world = _context.World;
            IWorldView view = world.View;
            TribeId tribe = world.LocalTribe;
            int hover = _input.Inside ? Hovered(_input.Point) : -1;
            int held = _input.Held ? hover : -1;
            int blink = ((int)(realTime * 4.0)) & 1;
            // At the original's 30 fps that is 7.5 toggles a second, kept in real time here so the blink does not follow our
            // frame rate.
            int fightBlink = ((int)(realTime * 7.5)) & 1;
            int income = view.SpellCharging.LastIncome(tribe);
            int health = ShamanHealth(view, tribe, out int maxHealth);
            int lives = view.ShamanLife != null ? view.ShamanLife.LivesLeft(tribe) : -1;
            bool fighting = maxHealth > 0 && health > 0 && ShamanFighting(view, tribe);
            long economy = world.Version(HudDataKind.Economy);
            long census = world.Version(HudDataKind.Census);
            int scale = _context.Scale != null ? _context.Scale.Version : 0;
            if (economy == _seenEconomy && census == _seenCensus && scale == _seenScale && hover == _seenHover && held == _seenHeld && _current == _seenPage
                && blink == _seenBlink && income == _seenIncome && health == _seenHealth && lives == _seenLives && fighting == _seenFighting
                && (!fighting || fightBlink == _seenFightBlink))
            {
                return;
            }

            _seenEconomy = economy;
            _seenCensus = census;
            _seenScale = scale;
            _seenHover = hover;
            _seenHeld = held;
            _seenPage = _current;
            _seenBlink = blink;
            _seenFightBlink = fightBlink;
            _seenIncome = income;
            _seenHealth = health;
            _seenLives = lives;
            _seenFighting = fighting;
            _graphic.Begin();
            int labels = 0;

            // Tabs: buildings, spells, followers (hud.json order). The shown page's tab: the lit frame joined to the page below
            // (758–766, no bottom edge), icon unlit; any other: rest frame (740), icon lit only while hovered (Krampus, F13
            // batch 4).
            for (int i = 0; i < _pages.Count; i++)
            {
                RectInt r = TabRect(i);
                _graphic.AddFrame(i == _current ? HudPieces.TabFrameHover : HudPieces.TabFrame, r);
                Centred(_tabIcons[i][i != _current && hover == TabHover(i) ? 1 : 0], r);
            }

            // Header: shaman (back: hover / normal; her sprite on top, UpdatePortrait), health bar, query (disabled), commandee toggle.
            RectInt shaman = SidePanelLayout.Shaman;
            // The frame, then the back inside it; her sprite on top (UpdatePortrait).
            _graphic.AddFrame(hover == HoverShaman && held != HoverShaman ? HudPieces.ShamanFrameHeld : HudPieces.ShamanFrame, shaman, half: true);
            _graphic.AddFill(ShamanInner, ShamanBackOf(held == HoverShaman && maxHealth > 0 && health > 0, fighting, fightBlink));
            RectInt hp = SidePanelLayout.Health;
            _graphic.AddFrame(HudPieces.BarWell, hp);
            int inner = hp.height - 4;
            int filled = PanelBars.Health(health, maxHealth, inner);
            _graphic.AddFill(new RectInt(hp.x + 2, hp.y + 2, hp.width - 4, inner), Back);
            _graphic.AddFill(new RectInt(hp.x + 2, hp.y + 2 + inner - filled, hp.width - 4, filled), HealthFill);
            // Query (disabled until the encyclopaedia, Q9): small frame, its "?" (hfx 105) opaque.
            _graphic.AddFrame(HudPieces.SmallFrame, SidePanelLayout.Query);
            Centred("query", SidePanelLayout.Query);

            // Tribe boxes: one colour box per other tribe of the level (widgets 6–11) in its colour (plan F19.4.5), laid out
            // for how many there are when the level started; a defeated tribe's box is left empty; an ally's is pushed in (the
            // 1.5, in every game).
            int rivals = Rivals(world);
            bool compact = TribeBoxLayout.Compact(rivals);
            for (int box = 0; box < rivals; box++)
            {
                if (!world.Economy(_rivals[box]).Defeated)
                {
                    int raw = _rivals[box].Raw;
                    bool ally = view.Relations.IsAllied(tribe, _rivals[box]);
                    _graphic.AddFrame(ally ? HudPieces.TribeBoxHeld(raw) : HudPieces.TribeBox(raw), TribeBoxLayout.Slot(rivals, box), half: compact);
                }
            }

            RectInt toggle = SidePanelLayout.Toggle;
            // on → the sunken frame (785–793) and the lit globe 877; off → rest (767–775), hovered or held 776–784; the icon
            // one frame on (876 / 878) only while a button is held on it.
            _graphic.AddFrame(LocalCounts ? HudPieces.ToggleFrameOn : hover == HoverToggle ? HudPieces.ToggleFrameHover : HudPieces.ToggleFrame, toggle);
            Centred(ToggleIcons[(LocalCounts ? 2 : 0) + (held == HoverToggle ? 1 : 0)], toggle);

            // Totals: total (Σ follower types) and the housing bar; then one count per type (0 = no text, as the 1.5).
            FollowerCensus counts = world.Census;
            RectInt totals = SidePanelLayout.Totals;
            int total = 0;
            _countShown = 0;
            if (counts != null)
            {
                int[] order = Order(view, counts);
                for (int o = 0; o < order.Length && _countShown < MaxCounts; o++)
                {
                    int t = order[o];
                    int n = Slots.Sources.FollowerSlotSource.TypeTotal(counts, tribe, t);
                    total += n;
                    if (_countTypes[_countShown] != counts.TypeAt(t) || _countIcons[_countShown] == null)
                    {
                        string name = "count-" + RoleName(view, counts.TypeAt(t)); // once per match
                        _countIcons[_countShown] = new[] { name, name + "-lit" };
                    }

                    _countTypes[_countShown] = counts.TypeAt(t);
                    _countColumns[_countShown++] = t;
                }
            }

            ref readonly TribeEconomyState state = ref world.Economy(tribe);
            // Filled from the bottom (h · cur / max, never the whole bar below max); the total's count sits under the bar
            // (bottom − 10). Small-frame cells: pressed beats hover.
            _graphic.AddFrame(held == HoverTotal ? HudPieces.SmallFrameHeld : hover == HoverTotal ? HudPieces.SmallFrameHover : HudPieces.SmallFrame, totals);
            _graphic.AddFrame(HudPieces.BarWell, new RectInt(totals.x + 4, totals.y + 4, totals.width - 8, totals.height - 8 - CountBand));
            var well = new RectInt(totals.x + 6, totals.y + 6, totals.width - 12, totals.height - 12 - CountBand);
            int fill = PanelBars.Housing(state.GrowthPeople + 1, view.Tribes.PeopleCap(tribe), well.height, out bool full);
            _graphic.AddFill(well, full ? (blink == 0 ? HousingFull : HousingFill) : HousingBack);
            if (!full)
            {
                int h = Math.Min(well.height, fill);
                _graphic.AddFill(new RectInt(well.x, well.yMax - h, well.width, h), HousingFill);
            }

            Label(labels++, total, totals);
            _shownTotal = total;
            _shownCap = view.Tribes.PeopleCap(tribe);

            // One small-frame cell per type: its icon (lit while pressed) and count; ghosted, empty, when the tribe has none.
            for (int c = 0; c < _countShown; c++)
            {
                RectInt r = CountRect(c);
                int n = counts != null ? Slots.Sources.FollowerSlotSource.TypeTotal(counts, tribe, _countColumns[c]) : 0;
                string frame = held == HoverCount + c ? HudPieces.SmallFrameHeld : hover == HoverCount + c ? HudPieces.SmallFrameHover : HudPieces.SmallFrame;
                _graphic.AddFrame(frame, r, n > 0 ? (byte)255 : SlotModel.GhostAlpha);
                if (n > 0)
                {
                    string icon = _countIcons[c][held == HoverCount + c ? 1 : 0];
                    _graphic.AddIcon(icon, r.x + ((r.width - (int)IconWidth(icon)) / 2), r.y + 2);
                    Label(labels++, n, r);
                }
            }

            // Charge-rate bar: dark back over the inner rect, then 1 px columns every 2 px; green from 200/256 of the width (the optimum).
            RectInt bar = SidePanelLayout.ChargeRate;
            int width = bar.width - 4;
            int level = PanelBars.ChargeLevel(income, view.SpellCharging.OptimalIncome(tribe), width);
            int zone = PanelBars.ChargeZoneEnd(width);
            _graphic.AddFill(new RectInt(bar.x + 2, bar.y + 2, width, bar.height - 4), RateBack);
            for (int x = 0; x < width; x += 2)
            {
                bool on = x < level;
                Color32 colour = x < zone ? (on ? LowFilled : LowEmpty) : (on ? ZoneFilled : ZoneEmpty);
                _graphic.AddFill(new RectInt(bar.x + 2 + x, bar.y + 2, 1, bar.height - 4), colour);
            }

            _graphic.Commit(true);
            ShowLives(lives);
            for (int i = labels; i < _labels.Length; i++)
            {
                if (_labels[i] != null && _labels[i].gameObject.activeSelf)
                {
                    _labels[i].gameObject.SetActive(false);
                }
            }
        }

        private const int HoverShaman = 100;
        private const int HoverTotal = 102;

        private static RectInt ShamanInner =>
            new RectInt(SidePanelLayout.Shaman.x + ShamanFrame, SidePanelLayout.Shaman.y + ShamanFrame,
                SidePanelLayout.Shaman.width - (2 * ShamanFrame), SidePanelLayout.Shaman.height - (2 * ShamanFrame));
        private const int HoverToggle = 101;
        private const int HoverCount = 200;

        // Tooltip widget ids of the pages' slots: past every other HUD part (scanner 2000), one run per page.
        private const int PageWidgetBase = 1 << 20;
        private const int PageWidgetStride = 1 << 12;

        private static int TabHover(int i) => i;

        private static readonly Dictionary<int, TextKey> TooltipKeys = new Dictionary<int, TextKey>();
        private int _shownTotal;
        private int _shownCap;

        /// <summary>
        /// The tooltip of the panel part under the pointer (plan F13.6, toggle 758, shaman 759, totals 761 "(%d of %d)", type
        /// counts 762–766, else the page's slot): false when none. <paramref name="widget"/> names the part (a new one restarts
        /// the wait); <paramref name="arg0"/> / <paramref name="arg1"/> fill the text's {0} / {1}.
        /// </summary>
        public bool TryGetTooltip(out TextKey key, out int widget, out int arg0, out int arg1)
        {
            key = default;
            widget = -1;
            arg0 = 0;
            arg1 = 0;
            if (_context?.World == null)
            {
                return false;
            }

            // The pages sit below this panel's own rect (their own raycast targets on the slots canvas), so the pointer over a
            // page is outside the panel: only the panel's parts need the pointer inside it.
            int hover = _input.Inside ? Hovered(_input.Point) : -1;
            int id = -1;
            if (hover >= 0 && hover < _pages.Count)
            {
                string page = _pages[hover].Page?.Id;
                id = page == "buildings" ? 754 : page == "spells" ? 755 : page == "followers" ? 756 : -1;
            }
            else if (hover == HoverShaman)
            {
                id = 759;
            }
            else if (hover == HoverToggle)
            {
                id = 758;
            }
            else if (hover == HoverTotal)
            {
                id = 761;
                arg0 = _shownTotal;
                arg1 = _shownCap;
            }
            else if (hover >= HoverCount && hover - HoverCount < _countShown && _context.World.View != null)
            {
                string role = RoleName(_context.World.View, _countTypes[hover - HoverCount]);
                id = role == "brave" ? 762 : role == "warrior" ? 763 : role == "firewarrior" ? 764 : role == "preacher" ? 765 : role == "spy" ? 766 : -1;
            }

            if (id >= 0)
            {
                if (!TooltipKeys.TryGetValue(id, out key))
                {
                    key = OriginalText.Id(id);
                    TooltipKeys[id] = key;
                }

                widget = hover;
                return true;
            }

            if (hover < 0 && _current >= 0 && _current < _pages.Count)
            {
                SlotPagePresenter page = _pages[_current];
                key = page.HoveredTooltip;
                widget = PageWidgetBase + (_current * PageWidgetStride) + page.HoveredKey + 1; // each slot its own widget
                return page.Visible && !key.IsEmpty;
            }

            return false;
        }

        private int Hovered(Vector2Int point)
        {
            int tab = TabAt(point);
            if (tab >= 0)
            {
                return TabHover(tab);
            }

            if (SidePanelLayout.Shaman.Contains(point))
            {
                return HoverShaman;
            }

            if (SidePanelLayout.Totals.Contains(point))
            {
                return HoverTotal;
            }

            if (SidePanelLayout.Toggle.Contains(point))
            {
                return HoverToggle;
            }

            for (int c = 0; c < _countShown; c++)
            {
                if (CountRect(c).Contains(point))
                {
                    return HoverCount + c;
                }
            }

            return -1;
        }

        // The shaman box: a clip (RectMask2D) over SidePanelLayout.Shaman holding one image, drawn above the panel's graphic.
        private static Image CreatePortrait(RectTransform parent)
        {
            RectInt box = ShamanInner;
            var clip = new GameObject("Shaman portrait", typeof(RectTransform), typeof(RectMask2D));
            var clipRect = (RectTransform)clip.transform;
            clipRect.SetParent(parent, false);
            clipRect.anchorMin = new Vector2(0f, 1f);
            clipRect.anchorMax = new Vector2(0f, 1f);
            clipRect.pivot = new Vector2(0f, 1f);
            clipRect.anchoredPosition = new Vector2(box.x, -box.y);
            clipRect.sizeDelta = new Vector2(box.width, box.height);

            var go = new GameObject("Sprite", typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(clipRect, false);
            // Her feet (the sprite's pivot) PortraitFeet px above the box's bottom, centred across; shadow texels (translucent
            // black) are cut away.
            rect.anchorMin = new Vector2(0.5f, 0f);
            rect.anchorMax = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, PortraitFeet);
            Image image = go.AddComponent<Image>();
            image.raycastTarget = false;
            image.enabled = false;
            Shader cutout = Shader.Find(PortraitShader);
            if (cutout != null)
            {
                image.material = new Material(cutout) { name = "Shaman portrait (no shadow)" };
            }
            return image;
        }

        // The local shaman's sprite as the world draws her now (pose, frame, direction from the camera); nothing when she is dead
        // or gone. Every frame (she animates between redraws); the image changes only when the sprite does.
        private void UpdatePortrait()
        {
            PortraitFrame frame = default;
            IHudWorld world = _context.World;
            if (Portraits != null)
            {
                EntityId shaman = world.View.ShamanLife.ShamanOf(world.LocalTribe);
                if (!shaman.IsNone)
                {
                    frame = Portraits.Portrait(shaman);
                }
            }

            Recolour(frame.Mask, frame.Sprite != null ? frame.Tribe : 0);
            ShowPortrait(frame.Sprite);
        }

        // The tribe's colours on the portrait, as the world draws her: the sheet's shade mask and her colour row
        // (PortraitShader reads the global _TribeRamps like the people's batch, plan F19.4.4).
        private void Recolour(Texture mask, int tribe)
        {
            Material material = _portrait.material;
            if ((ReferenceEquals(mask, _portraitMask) && tribe == _portraitTribe) || material == null || !material.HasProperty(MaskTexId))
            {
                return;
            }

            _portraitMask = mask;
            _portraitTribe = tribe;
            material.SetTexture(MaskTexId, mask != null ? mask : Texture2D.blackTexture);
            material.SetFloat(TribePropertyId, tribe);
            _portrait.SetMaterialDirty();
        }

        private void ShowPortrait(Sprite sprite)
        {
            if (ReferenceEquals(sprite, _portraitShown))
            {
                return;
            }

            _portraitShown = sprite;
            _portrait.sprite = sprite;
            _portrait.enabled = sprite != null;
            if (sprite != null)
            {
                Rect r = sprite.rect; // sheet texels = original pixels = canvas units
                _portrait.rectTransform.sizeDelta = new Vector2(r.width, r.height);
                _portrait.rectTransform.pivot = new Vector2(sprite.pivot.x / r.width, sprite.pivot.y / r.height);
            }
        }

        // Held (and alive) → white; else fighting and the blink's on half → the alert slot; else the normal back.
        private static Color32 ShamanBackOf(bool held, bool fighting, int blink)
        {
            if (held)
            {
                return ShamanBackHeld;
            }

            if (fighting && blink == 0)
            {
                return ShamanBackFight;
            }

            return ShamanBack;
        }

        private static bool ShamanFighting(IWorldView view, TribeId tribe)
        {
            EntityId shaman = view.ShamanLife.ShamanOf(tribe);
            return !shaman.IsNone && view.Fights != null && view.Fights.FightOf(shaman) >= 0;
        }

        private static int ShamanHealth(IWorldView view, TribeId tribe, out int max)
        {
            max = 0;
            EntityId shaman = view.ShamanLife.ShamanOf(tribe);
            if (shaman.IsNone || !view.Entities.Units.TryRead(shaman, out int slot))
            {
                return 0;
            }

            ref readonly UnitData unit = ref view.Entities.Units.Read(slot);
            max = unit.MaxHealth;
            return unit.Health;
        }

        private static string RoleName(IWorldView view, DefinitionIndex unit) =>
            Slots.Sources.FollowerSlotSource.RoleIcon(view.Definitions.Unit(unit).Role);

        // Census types in the followers page's column order (once per match).
        private int[] Order(IWorldView view, FollowerCensus counts)
        {
            if (_order.Length != counts.TypeCount)
            {
                HudPageLayout page = null;
                foreach (HudPageLayout p in _layout.Pages)
                {
                    if (p.Source == Slots.Sources.FollowerSlotSource.SourceKind)
                    {
                        page = p;
                    }
                }

                _order = Slots.Sources.FollowerSlotSource.Order(view, counts, page?.Slots);
            }

            return _order;
        }

        private float IconWidth(string icon) => _context.Atlas != null ? _context.Atlas.SizeOf(icon).x : 0f;

        private void Centred(string icon, RectInt r)
        {
            if (_context.Atlas == null)
            {
                return;
            }

            Vector2 size = _context.Atlas.SizeOf(icon);
            _graphic.AddIcon(icon, r.x + ((r.width - Mathf.RoundToInt(size.x)) / 2), r.y + ((r.height - Mathf.RoundToInt(size.y)) / 2));
        }

        // First release (skirmish shaman lives): "×n" in the shaman box's bottom-right corner while her lives are limited; the
        // original has no lives, so nothing shows with infinite ones (−1). Over the portrait (drawn after the panel's graphic).
        private void ShowLives(int lives)
        {
            if (lives < 0)
            {
                if (_livesLabel != null && _livesLabel.gameObject.activeSelf)
                {
                    _livesLabel.gameObject.SetActive(false);
                }

                return;
            }

            if (_livesLabel == null)
            {
                _livesLabel = NewLabel("ShamanLives");
                _livesLabel.alignment = TextAlignmentOptions.BottomRight;
            }

            if (!_livesLabel.gameObject.activeSelf)
            {
                _livesLabel.gameObject.SetActive(true);
            }

            _livesLabel.transform.SetAsLastSibling();
            _livesLabel.SetText("×{0}", lives);
            RectInt box = ShamanInner;
            _livesLabel.rectTransform.anchoredPosition = new Vector2(box.x, -box.y);
            _livesLabel.rectTransform.sizeDelta = new Vector2(box.width - 1, box.height);
        }

        private TextMeshProUGUI _livesLabel;
        private int _seenLives = -2;

        // A count, centred, 10 px above the bottom of r (in the original: %02d under 100, %03d above).
        private void Label(int index, int value, RectInt r)
        {
            if (index >= _labels.Length)
            {
                return;
            }

            TextMeshProUGUI label = _labels[index];
            if (label == null)
            {
                label = NewLabel("Count");
                _labels[index] = label;
            }

            if (!label.gameObject.activeSelf)
            {
                label.gameObject.SetActive(true);
            }

            label.SetText(value < 10 ? "0{0}" : "{0}", value);
            label.rectTransform.anchoredPosition = new Vector2(r.x, -(r.yMax - 10));
            label.rectTransform.sizeDelta = new Vector2(r.width, 10f);
        }

        private TextMeshProUGUI NewLabel(string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(_rect, false);
            TextMeshProUGUI label = go.AddComponent<TextMeshProUGUI>();
            label.raycastTarget = false;
            label.alignment = TextAlignmentOptions.Top;
            label.fontSize = 8f;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.color = Color.white;
            if (_context.Theme != null && _context.Theme.Font != null)
            {
                label.font = _context.Theme.Font;
            }

            RectTransform rt = label.rectTransform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            return label;
        }
    }
}
