using Populous.Data.Spectator;
using Populous.Spectator;
using Populous.UI.Slots;
using Populous.UI.Slots.Views;
using Populous.UI.Theme;
using TMPro;
using UnityEngine;

namespace Populous.UI.Hud.Spectator
{
    /// <summary>
    /// The spectator's event feed (plan F19.7 P8): the newest lines of the <see cref="SpectatorLog"/> (a battle starting, a
    /// shaman dying, a spell, a tribe falling…) at the top right of the screen, each with its tribe's colour box; a line goes
    /// after <see cref="SpectatorFeedLayout.ShowMs"/>. A click on a line is only queued (<see cref="TakeJump"/>): the
    /// composition root shows its hotspot, or takes the camera there. One mesh and six labels, rebuilt when a line comes or
    /// goes, the pointer moves to another line or the language changes.
    /// </summary>
    public sealed class SpectatorEventFeed : IHudPresenter
    {
        private readonly RectTransform _rect;
        private readonly SlotPageGraphic _graphic;
        private readonly SlotPageInput _input;
        private readonly HudLabel[] _labels = new HudLabel[SpectatorFeedLayout.Rows];
        private readonly int[] _shownSerials = new int[SpectatorFeedLayout.Rows];
        private readonly int[] _rowLine = new int[SpectatorFeedLayout.Rows];
        private HudContext _context;
        private UiPointerGate _gate;
        private int _rows;
        private int _seenVersion = -1;
        private int _seenText = -1;
        private int _seenHover = -2;
        private int _seenScale = -1;
        private bool _pending;
        private SpectatorLogEntry _jump;

        /// <summary>A feed on <paramref name="live"/> (HudRoot.Layer(HudLayer.Live)), hidden until it has a log and is active.</summary>
        public SpectatorEventFeed(RectTransform live)
        {
            var go = new GameObject("Spectator feed", typeof(RectTransform));
            go.transform.SetParent(live, false);
            _rect = (RectTransform)go.transform;
            _rect.anchorMin = _rect.anchorMax = _rect.pivot = new Vector2(0f, 1f);
            _graphic = go.AddComponent<SlotPageGraphic>();
            _graphic.raycastTarget = true;
            _input = go.AddComponent<SlotPageInput>();
            go.SetActive(false);
        }

        /// <summary>True while the match is watched and the overlay is not hidden (set by the composition root).</summary>
        public bool Active { get; set; }

        /// <summary>The lines (the session's feed log); null hides the feed.</summary>
        public SpectatorLog Log { get; set; }

        /// <summary>The kinds the log's entries name.</summary>
        public SpectatorCatalog Catalog { get; set; }

        /// <summary>The texts (null: no lines).</summary>
        public SpectatorTexts Texts { get; set; }

        /// <summary>The log's clock (real ms, the hotspot tracker's) to age the lines; null: lines never go.</summary>
        public System.Func<long> Clock { get; set; }

        /// <summary>Whether the feed is on screen now.</summary>
        public bool Shown => _rect.gameObject.activeSelf;

        /// <summary>Lines shown now.</summary>
        public int Rows => _rows;

        /// <summary>The text of line <paramref name="row"/> (tests).</summary>
        public string TextAt(int row) => (uint)row < (uint)_rows && _labels[row] != null ? _labels[row].Text.text : null;

        /// <summary>The feed's rect (tests).</summary>
        public RectTransform Rect => _rect;

        /// <inheritdoc/>
        public void Bind(HudContext context)
        {
            _context = context;
            _input.Keys = context?.Keys;
            _graphic.SetAtlas(context?.Atlas);
            if (_gate != context?.Gate)
            {
                _gate?.Remove(_rect);
                _gate = context?.Gate;
                _gate?.Add(_rect);
            }

            _pending = false;
            _seenVersion = -1;
        }

        /// <inheritdoc/>
        public void Tick(double realTime)
        {
            IHudWorld world = _context?.World;
            int rows = Active && Log != null && Texts != null && world != null && world.HasMatch ? Visible() : 0;
            bool show = rows > 0;
            if (_rect.gameObject.activeSelf != show)
            {
                _rect.gameObject.SetActive(show);
                _seenVersion = -1;
            }

            if (!show)
            {
                _rows = 0;
                _pending = false;
                return;
            }

            Place();
            HandleInput(rows);
            Draw(rows, world);
        }

        /// <inheritdoc/>
        public void Unbind()
        {
            _context = null;
            _gate?.Remove(_rect);
            _gate = null;
            _pending = false;
            _rows = 0;
            _graphic.SetAtlas(null);
            _rect.gameObject.SetActive(false);
        }

        /// <summary>The line last clicked, once; false when none.</summary>
        public bool TakeJump(out SpectatorLogEntry line)
        {
            line = _jump;
            bool taken = _pending;
            _pending = false;
            return taken;
        }

        /// <summary>Clicks line <paramref name="row"/> as the left button would; false when there is none.</summary>
        public bool Press(int row)
        {
            if ((uint)row >= (uint)_rows || Log == null || _rowLine[row] >= Log.Count)
            {
                return false;
            }

            _jump = Log[_rowLine[row]];
            _pending = true;
            _context?.Sounds.Play(Populous.Data.Audio.UiSound.Click);
            return true;
        }

        /// <summary>The tooltip of the line under the pointer; false when none.</summary>
        public bool TryGetTooltip(out string text, out int widget)
        {
            text = null;
            widget = -1;
            if (!Shown || !_input.Inside || Texts == null)
            {
                return false;
            }

            widget = SpectatorFeedLayout.HitTest(_input.Point, _rows);
            if (widget < 0)
            {
                return false;
            }

            text = Texts.Get(SpectatorTexts.FeedTip);
            return true;
        }

        // The log's newest lines still young enough, newest first.
        private int Visible()
        {
            long now = Clock != null ? Clock() : long.MinValue;
            int rows = 0;
            for (int i = 0; i < Log.Count && rows < SpectatorFeedLayout.Rows; i++)
            {
                if (Clock != null && now - Log[i].Ms >= SpectatorFeedLayout.ShowMs)
                {
                    break; // newest first: the rest are older
                }

                _rowLine[rows++] = i;
            }

            return rows;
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
            float screen = scale != null ? scale.VirtualSize.x : HudScaler.VirtualWidth;
            _rect.anchoredPosition = new Vector2(SpectatorFeedLayout.Left(screen), -SpectatorFeedLayout.Top);
        }

        private void HandleInput(int rows)
        {
            _rows = rows;
            Vector2 size = SpectatorFeedLayout.Size(rows);
            if (_rect.sizeDelta != size)
            {
                _rect.sizeDelta = size; // only the lines shown catch the pointer (UiPointerGate)
            }

            if (_input.Take(out Vector2Int point, out SlotAction action, out _) && (action & SlotAction.Primary) != 0)
            {
                Press(SpectatorFeedLayout.HitTest(point, rows));
            }
        }

        private void Draw(int rows, IHudWorld world)
        {
            int hover = _input.Inside ? SpectatorFeedLayout.HitTest(_input.Point, rows) : -1;
            int version = Log.Version * (SpectatorFeedLayout.Rows + 1) + rows;
            if (version == _seenVersion && Texts.Version == _seenText && hover == _seenHover)
            {
                return;
            }

            _seenVersion = version;
            _seenText = Texts.Version;
            _seenHover = hover;
            _graphic.Begin();
            TMP_FontAsset font = _context.Theme != null ? _context.Theme.Font : null;
            for (int row = 0; row < SpectatorFeedLayout.Rows; row++)
            {
                ref HudLabel label = ref _labels[row];
                if (row >= rows)
                {
                    label?.Show(false);
                    _shownSerials[row] = 0;
                    continue;
                }

                ref readonly SpectatorLogEntry line = ref Log[_rowLine[row]];
                _graphic.AddFrame(row == hover ? HudPieces.SmallFrameHover : HudPieces.TooltipFrame, SpectatorFeedLayout.Row(row));
                if (!line.Tribe.IsNeutral)
                {
                    _graphic.AddFrame(HudPieces.TribeBox(line.Tribe.Raw), SpectatorFeedLayout.Box(row));
                }

                if (label == null)
                {
                    label = new HudLabel(_rect, "Line", 7f, new Color32(255, 240, 180, 255), TextAlignmentOptions.Left);
                    label.Place(SpectatorFeedLayout.Text(row));
                }

                label.Font(font);
                label.Show(true);
                if (_shownSerials[row] != line.Serial || _seenTextOf[row] != Texts.Version)
                {
                    _shownSerials[row] = line.Serial;
                    _seenTextOf[row] = Texts.Version;
                    label.Set(Texts.Line(in line, Catalog, world.View));
                }
            }

            _graphic.Commit(true);
        }

        private readonly int[] _seenTextOf = new int[SpectatorFeedLayout.Rows];
    }
}
