using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Data.Spectator;
using Populous.Spectator;
using Populous.UI.Slots.Views;
using Populous.UI.Theme;
using TMPro;
using UnityEngine;

namespace Populous.UI.Hud.Spectator
{
    /// <summary>
    /// The director's badge (plan F19.7 P11): a plate at the bottom of the 3D view with the director's mode (auto, manual
    /// with the seconds before it drives again, off; the tribe it is locked to) and why the camera shows what it shows (the
    /// shot's feed line, its hotspot group, the toured base). It stays in cinema mode, when the rest of the HUD is hidden.
    /// Text is made again only when the shot, the mode's numbers or the language change.
    /// </summary>
    public sealed class SpectatorBadge : IHudPresenter
    {
        /// <summary>The plate's width.</summary>
        public const int Width = 300;

        /// <summary>The plate's height.</summary>
        public const int Height = 30;

        /// <summary>Pixels from the screen's bottom edge.</summary>
        public const int Bottom = 8;

        private static readonly Color32 ModeInk = new Color32(255, 227, 154, 255);
        private static readonly Color32 ReasonInk = new Color32(255, 255, 255, 255);

        private readonly RectTransform _rect;
        private readonly SlotPageGraphic _graphic;
        private HudContext _context;
        private UiPointerGate _gate;
        private HudLabel _mode;
        private HudLabel _reason;
        private long _seen = long.MinValue;
        private int _seenScale = -1;
        private int _seenText = -1;

        /// <summary>A badge on <paramref name="layer"/> (the popups layer: above the hidden HUD in cinema mode).</summary>
        public SpectatorBadge(RectTransform layer)
        {
            var go = new GameObject("Spectator badge", typeof(RectTransform));
            go.transform.SetParent(layer, false);
            _rect = (RectTransform)go.transform;
            _rect.anchorMin = _rect.anchorMax = _rect.pivot = new Vector2(0f, 1f);
            _graphic = go.AddComponent<SlotPageGraphic>();
            _graphic.raycastTarget = true;
            go.SetActive(false);
        }

        /// <summary>True while the match is watched (set by the composition root).</summary>
        public bool Active { get; set; }

        /// <summary>The director it reports; null hides the badge.</summary>
        public Director Director { get; set; }

        /// <summary>The feed lines (the shot's reason when its hotspot wrote one).</summary>
        public SpectatorLog Log { get; set; }

        /// <summary>The texts (null hides the badge).</summary>
        public SpectatorTexts Texts { get; set; }

        /// <summary>The match is seen through the locked tribe's fog (plan F13.12 Q6).</summary>
        public bool SeesAsTribe { get; set; }

        /// <summary>In cinema mode the plate leaves the panel's room (the 3D view takes the whole screen).</summary>
        public bool Cinema { get; set; }

        /// <summary>Whether it is on screen.</summary>
        public bool Shown => _rect.gameObject.activeSelf;

        /// <summary>The mode line (tests).</summary>
        public string ModeText => _mode != null ? _mode.Text.text : null;

        /// <summary>The reason line (tests).</summary>
        public string ReasonText => _reason != null ? _reason.Text.text : null;

        /// <summary>The plate's rect (tests, pointer).</summary>
        public RectTransform Rect => _rect;

        /// <inheritdoc/>
        public void Bind(HudContext context)
        {
            _context = context;
            _graphic.SetAtlas(context?.Atlas);
            if (_gate != context?.Gate)
            {
                _gate?.Remove(_rect);
                _gate = context?.Gate;
                _gate?.Add(_rect);
            }

            if (_mode == null)
            {
                _mode = new HudLabel(_rect, "Mode", 8f, ModeInk, TextAlignmentOptions.TopLeft);
                _mode.Place(new RectInt(10, 4, Width - 20, 11));
                _reason = new HudLabel(_rect, "Reason", 7f, ReasonInk, TextAlignmentOptions.TopLeft);
                _reason.Place(new RectInt(10, 16, Width - 20, 11));
            }

            TMP_FontAsset font = context?.Theme != null ? context.Theme.Font : null;
            _mode.Font(font);
            _reason.Font(font);
            _seen = long.MinValue;
            _seenScale = -1;
        }

        /// <inheritdoc/>
        public void Tick(double realTime)
        {
            IHudWorld world = _context?.World;
            bool show = Active && Director != null && Texts != null && world != null && world.HasMatch;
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
            DirectorShot shot = Director.Shot;
            int seconds = (int)((Director.ManualLeftMs + 999) / 1000);
            int logVersion = Log != null ? Log.Version : 0;
            long print = shot.Serial;
            print = (print * 5) + (int)shot.State;
            print = (print * 9) + Director.Locked.Raw;
            print = (print * 2) + IntMath.Bit(SeesAsTribe);
            print = (print * 9) + shot.Tribe.Raw;
            print = (print * 701) + seconds;
            int focusLines = shot.State == DirectorState.Focus ? logVersion : 0;
            print = (print * 1000003) + focusLines;
            if (print == _seen && Texts.Version == _seenText)
            {
                return;
            }

            _seen = print;
            _seenText = Texts.Version;
            _mode.Set(Mode(shot, seconds));
            _reason.Set(Reason(shot, world));
        }

        /// <inheritdoc/>
        public void Unbind()
        {
            _context = null;
            _gate?.Remove(_rect);
            _gate = null;
            _graphic.SetAtlas(null);
            _rect.gameObject.SetActive(false);
        }

        /// <summary>True when <paramref name="point"/> (virtual px of the screen, y down) is on the plate.</summary>
        public bool Contains(Vector2 point)
        {
            Vector2 at = _rect.anchoredPosition;
            return Shown && point.x >= at.x && point.x < at.x + Width && point.y >= -at.y && point.y < -at.y + Height;
        }

        private string Mode(in DirectorShot shot, int seconds)
        {
            string mode;
            if (shot.State == DirectorState.Off)
            {
                mode = Texts.Get(SpectatorTexts.ModeOff);
            }
            else if (shot.State == DirectorState.Manual)
            {
                mode = Texts.Get(SpectatorTexts.ModeManual) + " · "
                    + SpectatorTexts.Format(Texts.Get(SpectatorTexts.Returns), seconds.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }
            else
            {
                mode = Texts.Get(SpectatorTexts.ModeAuto);
            }

            TribeId locked = Director.Locked;
            return locked.IsNeutral ? mode : mode + " · " + SpectatorTexts.Format(Texts.Get(SeesAsTribe ? SpectatorTexts.SeesAs : SpectatorTexts.Locked), Texts.Tribe(locked));
        }

        private string Reason(in DirectorShot shot, IHudWorld world)
        {
            switch (shot.State)
            {
                case DirectorState.Off:
                    return Texts.Get(SpectatorTexts.Free);
                case DirectorState.Tour:
                case DirectorState.Manual when shot.Hotspot == 0:
                    return shot.Tribe.IsNeutral ? Texts.Get(SpectatorTexts.Nothing) : SpectatorTexts.Format(Texts.Get(SpectatorTexts.Tour), Texts.Tribe(shot.Tribe));
            }

            SpectatorCatalog catalog = Director.Hotspots.Catalog;
            for (int i = 0; Log != null && i < Log.Count; i++)
            {
                if (Log[i].Hotspot == shot.Hotspot)
                {
                    return Texts.Line(in Log[i], catalog, world.View);
                }
            }

            int index = Director.Hotspots.IndexOf(shot.Hotspot);
            if (index < 0)
            {
                return Texts.Get(SpectatorTexts.Nothing);
            }

            ref readonly Hotspot spot = ref Director.Hotspots[index];
            return Texts.Group(catalog.Groups[spot.Group].Id, spot.Tribe);
        }

        // Centred at the bottom of the 3D view (of the whole screen in cinema mode).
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
            _rect.sizeDelta = new Vector2(Width, Height);
            _rect.anchoredPosition = new Vector2(SpectatorBarLayout.Left(screen.x, panel, Width), -(screen.y - Height - Bottom));
            _graphic.Begin();
            _graphic.AddFrame(HudPieces.PanelBlock, new RectInt(0, 0, Width, Height), half: true);
            _graphic.Commit(true);
        }
    }
}
