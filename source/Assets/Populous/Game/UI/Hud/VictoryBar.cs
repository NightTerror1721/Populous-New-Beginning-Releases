using System.Globalization;
using Populous.Core.Identity;
using Populous.Simulation.Worship;
using Populous.UI.Hud.Spectator;
using Populous.UI.Slots.Views;
using Populous.UI.Theme;
using TMPro;
using UnityEngine;

namespace Populous.UI.Hud
{
    /// <summary>
    /// The victory gargoyle's bar (plan F19.6 §9.4): a thin bar at the top centre of the 3D view with how far the leading tribe
    /// is with the worship that wins the match, in that tribe's colour, its % beside it and the scanner's gold mark before it.
    /// Hidden at 0 % and in levels without a <c>win-match</c> trigger. No raycasts; the mesh is rebuilt only when the percent,
    /// the tribe or the place changes.
    /// </summary>
    public sealed class VictoryBar : IHudPresenter
    {
        /// <summary>The bar's block, virtual px.</summary>
        public static readonly Vector2Int Size = new Vector2Int(160, 14);

        /// <summary>The well the fill grows in, from the block's top left.</summary>
        public static readonly RectInt Well = new RectInt(14, 5, 116, 4);

        private static readonly RectInt Label = new RectInt(132, 2, 24, 10);
        private static readonly Color32 Backing = new Color32(24, 12, 0, 160); // readable over a bright sky
        private static readonly Color32 WellInk = new Color32(42, 22, 4, 255);
        private static readonly Color32 LabelInk = new Color32(255, 227, 154, 255);
        private static readonly Color32 MarkInk = Populous.UI.Scanner.ScannerOverlayGraphic.MarkInk;

        private readonly RectTransform _rect;
        private readonly SlotPageGraphic _graphic;
        private readonly HudLabel _label;
        private HudContext _context;
        private int _trigger = -1;
        private int _percent;
        private TribeId _leader;
        private int _seenScale = -1;
        private bool _seenStrip;

        /// <summary>A bar on <paramref name="live"/> (HudRoot.Layer(HudLayer.Live)), hidden until a tribe has a whole percent.</summary>
        public VictoryBar(RectTransform live)
        {
            var go = new GameObject("Victory bar", typeof(RectTransform));
            go.transform.SetParent(live, false);
            _rect = (RectTransform)go.transform;
            _rect.anchorMin = _rect.anchorMax = _rect.pivot = new Vector2(0f, 1f);
            _rect.sizeDelta = Size;
            _graphic = go.AddComponent<SlotPageGraphic>();
            _graphic.raycastTarget = false;
            _label = new HudLabel(_rect, "Percent", 8f, LabelInk, TextAlignmentOptions.MidlineRight);
            _label.Place(Label);
            go.SetActive(false);
        }

        /// <summary>The spectator's strip: the bar goes under it while it shows (null: none).</summary>
        public SpectatorTribeBar Strip { get; set; }

        /// <summary>Whether the bar is on screen.</summary>
        public bool Shown => _rect.gameObject.activeSelf;

        /// <summary>The percent shown (0 while hidden).</summary>
        public int Percent => _percent;

        /// <summary>The tribe shown (Neutral while hidden).</summary>
        public TribeId Leader => _leader;

        /// <summary>The bar's rect (tests).</summary>
        public RectTransform Rect => _rect;

        /// <summary>Filled width of the well at <paramref name="percent"/>: at least 1 px once above 0.</summary>
        public static int Fill(int percent) => percent <= 0 ? 0 : Mathf.Max(1, Well.width * Mathf.Min(percent, 100) / 100);

        /// <inheritdoc/>
        public void Bind(HudContext context)
        {
            _context = context;
            _graphic.SetAtlas(context?.Atlas);
            _label.Font(context?.Theme != null ? context.Theme.Font : null);
            _trigger = WorshipSites.FindWinMatch(context?.World?.View);
            _seenScale = -1;
            Hide();
        }

        /// <inheritdoc/>
        public void Tick(double realTime)
        {
            IHudWorld world = _context?.World;
            int percent = 0;
            TribeId leader = _trigger >= 0 && world != null && world.HasMatch
                ? WorshipSites.Leader(world.View, _trigger, out percent)
                : TribeId.Neutral;
            if (percent <= 0)
            {
                Hide();
                return;
            }

            Show(leader, percent);
            Place();
        }

        /// <inheritdoc/>
        public void Unbind()
        {
            _context = null;
            _trigger = -1;
            _graphic.SetAtlas(null);
            Hide();
        }

        /// <summary>Shows <paramref name="percent"/> of <paramref name="leader"/>; draws only on a change.</summary>
        internal void Show(TribeId leader, int percent)
        {
            if (!_rect.gameObject.activeSelf)
            {
                _rect.gameObject.SetActive(true);
            }

            if (percent == _percent && leader == _leader)
            {
                return;
            }

            _percent = percent;
            _leader = leader;
            _graphic.Begin();
            _graphic.AddFill(new RectInt(0, 0, Size.x, Size.y), Backing);
            for (int i = 0; i < 4; i++)
            {
                _graphic.AddFill(new RectInt(8 - i, 4 + i, (2 * i) + 1, 7 - (2 * i)), MarkInk); // a diamond, as on the scanner
            }

            _graphic.AddFill(Well, WellInk);
            _graphic.AddFill(new RectInt(Well.x, Well.y, Fill(percent), Well.height), HudTribeColours.Ui(_context?.Tribes, leader));
            _graphic.Commit(true);
            _label.Set(percent.ToString(CultureInfo.InvariantCulture) + "%"); // at most once per percent
        }

        private void Hide()
        {
            _percent = 0;
            _leader = TribeId.Neutral;
            if (_rect.gameObject.activeSelf)
            {
                _rect.gameObject.SetActive(false);
            }
        }

        // Centred over the 3D view as the spectator's strip, under it while it shows.
        private void Place()
        {
            HudScaler scale = _context.Scale;
            int version = scale != null ? scale.Version : 0;
            bool strip = Strip != null && Strip.Shown;
            if (version == _seenScale && strip == _seenStrip)
            {
                return;
            }

            _seenScale = version;
            _seenStrip = strip;
            float screen = scale != null ? scale.VirtualSize.x : HudScaler.VirtualWidth;
            float panel = scale != null ? scale.PanelWidthPixels / Mathf.Max(0.01f, scale.Scale) : 0f;
            int top = SpectatorBarLayout.Top + (strip ? SpectatorBarLayout.Size(1).y + SpectatorBarLayout.Gap : 0);
            _rect.anchoredPosition = new Vector2(SpectatorBarLayout.Left(screen, panel, Size.x), -top);
        }
    }
}
