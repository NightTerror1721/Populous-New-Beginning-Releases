using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation;
using Populous.Simulation.Entities;
using Populous.Simulation.Queries;
using Populous.UI.Hud.Ports;
using Populous.UI.Hud.Rendering;
using Populous.UI.Text;
using UnityEngine;
using EntityId = Populous.Core.Identity.EntityId;

namespace Populous.UI.Info
{
    /// <summary>
    /// The info popups over things: opened by a right click on a thing or by resting the pointer on it about a second, held
    /// while the pointer stays on the thing or the box, faded in and out by a dissolve; laid out by
    /// <see cref="ThingInfoLayout"/> from <see cref="ThingInfoQuery"/>. Up to 32 popups, one opened by the player at a time [P:
    /// the original's groups]. Plain C#: <see cref="Update"/> each frame, then <see cref="ThingInfoPanelView"/> draws what it
    /// laid out (sprites by name from the HUD atlas). No allocation per frame.
    /// </summary>
    public sealed class ThingInfoPresenter
    {
        /// <summary>The popups' sprites in the HUD atlas: this prefix + the names of <c>HfxSprites.Info</c> (HudSprites.InfoPrefix).</summary>
        public const string SpritePrefix = "info-";

        /// <summary>The original's popup slots.</summary>
        public const int MaxPopups = 32;

        // How long people may be missing from a site before its popup shows them gone. Told again to worship, they leave the
        // list at once and are counted again turns later; ordered twice a second, up to 0.92 s.
        private const float RecountSeconds = 1f;

        private readonly Popup[] _popups = new Popup[MaxPopups];
        private readonly List<string> _names = new List<string>();
        private readonly Dictionary<string, int> _keys = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly ThingInfoStyle _style;
        private readonly Dictionary<DefinitionIndex, int> _personKeys = new Dictionary<DefinitionIndex, int>();
        private readonly int[] _slotSprites = new int[64];
        private readonly bool[] _slotSelected = new bool[64];
        private readonly EntityId[] _scratch = new EntityId[64];
        private readonly ThingInfoOrder[] _commands = new ThingInfoOrder[ThingInfoQuery.MaxCommands];
        private readonly int[] _commandSprites = new int[ThingInfoQuery.MaxCommands];
        private readonly int[] _commandWidths = new int[ThingInfoQuery.MaxCommands];
        private int _pattern;
        private EntityId _resting = EntityId.None;
        private float _restingFor;
        private CellCoord? _restingPost;
        private float _restingPostFor;
        private float _clock;
        private int _screenHeight = 1;

        /// <summary>A presenter in <paramref name="style"/> (the original's and the 1.5's values when null).</summary>
        public ThingInfoPresenter(ThingInfoStyle style = null)
        {
            _style = style ?? new ThingInfoStyle();
            Scale = Math.Max(0.25f, _style.Scale);
            for (int i = 0; i < _popups.Length; i++)
            {
                _popups[i] = new Popup();
            }

            // The fixed icons at their keys; person and command icons get keys as they are first drawn.
            Fixed(ThingInfoIcon.Brave, "person-brave");
            Fixed(ThingInfoIcon.Log, "log");
            Fixed(ThingInfoIcon.Dismantle, "dismantle");
            Fixed(ThingInfoIcon.DismantleBlink, "dismantle-blink");
            Fixed(ThingInfoIcon.House, "house");
            Fixed(ThingInfoIcon.HouseHover, "house-hover");
            Fixed(ThingInfoIcon.HousePressed, "house-pressed");
            Fixed(ThingInfoIcon.Stalk, "stalk");
            Fixed(ThingInfoIcon.Selected, "selected");
            Fixed(ThingInfoIcon.Shaman, "person-shaman");
            Fixed(ThingInfoIcon.Leave, "vehicle");
            Fixed(ThingInfoIcon.LeaveHover, "vehicle-pressed");
        }

        /// <summary>The look and timings.</summary>
        public ThingInfoStyle Style => _style;

        /// <summary>The sprites' sizes (the HUD atlas of the theme); without one, command icons take a whole cell.</summary>
        public HudAtlas Atlas { get; set; }

        /// <summary>True when the atlas holds the popups' sprites (Populous &gt; Import &gt; HUD sprites).</summary>
        public bool HasSprites => Atlas != null && Atlas.Has(SpriteName((int)ThingInfoIcon.Brave));

        /// <summary>Screen pixels per popup pixel (<see cref="ThingInfoStyle.Scale"/>).</summary>
        public float Scale { get; }

        /// <summary>Seconds since the presenter started (blinks, presses).</summary>
        public float Clock => _clock;

        /// <summary>Popups showing.</summary>
        public int Count
        {
            get
            {
                int n = 0;
                foreach (Popup popup in _popups)
                {
                    n += popup.Active ? 1 : 0;
                }

                return n;
            }
        }

        /// <summary>The local player's guard post markers (kind 10 popups); none: no marker popups.</summary>
        public IGuardPostAnchorPort GuardPosts { get; set; }

        /// <summary>
        /// The guard post marker under the pointer this frame (set before <see cref="Update"/>), or null: resting on it opens
        /// its popup and keeps it held, as a thing's.
        /// </summary>
        public CellCoord? HoverPost { get; set; }

        /// <summary>The HUD atlas name of sprite key <paramref name="key"/> (null when none).</summary>
        public string SpriteName(int key) => key >= 0 && key < _names.Count ? _names[key] : null;

        /// <summary>
        /// Popup slot <paramref name="index"/> (0 … <see cref="MaxPopups"/> − 1) as laid out by the last <see cref="Update"/>;
        /// false when it shows nothing.
        /// </summary>
        public bool TryGet(int index, out ThingInfoFrame frame)
        {
            frame = default;
            Popup popup = (uint)index < (uint)_popups.Length ? _popups[index] : null;
            if (popup == null || !popup.Active || popup.Hidden || !popup.Measured || popup.Life.Visible <= 0f)
            {
                return false;
            }

            frame = new ThingInfoFrame(popup.Parts, popup.PartCount, popup.X, popup.Y, popup.W, popup.H, popup.Life.Visible, popup.Pattern,
                popup.Info.Kind, popup.Info.Health);
            return true;
        }

        /// <summary>
        /// Opens (or refreshes) the popup of <paramref name="target"/>; the other popups of its group, things of the same kind,
        /// fade out, the others stay (in the original: a person's popup does not close a building's).
        /// </summary>
        public void Open(EntityId target) => Open(target, false);

        // As Open; a worship site's popup (exempt) neither closes its group nor is closed by it (in the original: stone heads
        // among scenery, the vault and working buildings among buildings).
        private void Open(EntityId target, bool exempt)
        {
            Popup free = null;
            foreach (Popup popup in _popups)
            {
                if (popup.Active && !popup.Post && popup.Target == target)
                {
                    popup.Life.Refresh();
                    free = popup;
                }
                else if (popup.Active && !popup.Post && popup.Target.Kind == target.Kind && !exempt && !IsExempt(popup))
                {
                    popup.Life.Close();
                }
                else if (!popup.Active && free == null)
                {
                    free = popup;
                }
            }

            if (free == null || free.Active)
            {
                return;
            }

            free.Active = true;
            free.Auto = false;
            free.Uncounted = 0f;
            free.Missing = 0f;
            free.Post = false;
            free.Info = default;
            free.Target = target;
            free.Measured = false;
            free.Hidden = false;
            int hold = target.Kind == EntityKind.Building ? _style.BuildingHoldFrames : _style.HoldFrames;
            free.Life = ThingInfoLife.Open(hold);
            _pattern = (_pattern % Math.Max(1, _style.DissolvePatterns)) + 1;
            free.Pattern = _pattern;
        }

        /// <summary>
        /// Opens the popup of <paramref name="target"/> when it has one for <paramref name="viewer"/> (the 1.5's rules); false,
        /// and nothing changes, when it has none.
        /// </summary>
        public bool TryOpen(IWorldView world, TribeId viewer, EntityId target)
        {
            if (world == null || target.IsNone || !ThingInfoQuery.TryRead(world, target, viewer, _scratch, out ThingInfo info))
            {
                return false;
            }

            Open(target, info.Kind == ThingInfoKind.Worship || info.Kind == ThingInfoKind.Vault);
            return true;
        }

        /// <summary>
        /// Opens (or refreshes) the popup of the guard post marker on <paramref name="cell"/>; the other markers' popups fade out
        /// (one group). False, and nothing changes, when no marker stands there.
        /// </summary>
        public bool TryOpenPost(CellCoord cell)
        {
            if (GuardPosts == null || !GuardPosts.Has(cell))
            {
                return false;
            }

            Popup free = null;
            foreach (Popup popup in _popups)
            {
                if (popup.Active && popup.Post && popup.Cell == cell)
                {
                    popup.Life.Refresh();
                    free = popup;
                }
                else if (popup.Active && popup.Post)
                {
                    popup.Life.Close();
                }
                else if (!popup.Active && free == null)
                {
                    free = popup;
                }
            }

            if (free == null || free.Active)
            {
                return free != null;
            }

            free.Active = true;
            free.Auto = false;
            free.Uncounted = 0f;
            free.Missing = 0f;
            free.Post = true;
            free.Cell = cell;
            free.Info = default;
            free.Target = EntityId.None;
            free.SlotIds[0] = EntityId.None;
            free.Measured = false;
            free.Hidden = false;
            free.Life = ThingInfoLife.Open(_style.HoldFrames);
            _pattern = (_pattern % Math.Max(1, _style.DissolvePatterns)) + 1;
            free.Pattern = _pattern;
            return true;
        }

        /// <summary>Is the popup of the guard post marker on <paramref name="cell"/> showing?</summary>
        public bool IsPostOpen(CellCoord cell)
        {
            foreach (Popup popup in _popups)
            {
                if (popup.Active && popup.Post && popup.Cell == cell && !popup.Life.IsGone)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Is the popup of <paramref name="target"/> showing?</summary>
        public bool IsOpen(EntityId target)
        {
            foreach (Popup popup in _popups)
            {
                if (popup.Active && !popup.Post && popup.Target == target && !popup.Life.IsGone)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Closes every popup at once (a new match).</summary>
        public void Clear()
        {
            foreach (Popup popup in _popups)
            {
                popup.Active = false;
            }

            _resting = EntityId.None;
            _restingPost = null;
        }

        /// <summary>
        /// One frame: reads every popup's thing from <paramref name="world"/> as <paramref name="viewer"/> sees it, anchors
        /// it through <paramref name="anchors"/>, keeps it while <paramref name="pointer"/> (screen, y up) is on its box or
        /// <paramref name="hover"/> is its thing, opens the popup of a thing the pointer rested on, and lays them out for a
        /// screen <paramref name="screenHeight"/> pixels high.
        /// </summary>
        public void Update(IWorldView world, TribeId viewer, IThingAnchorPort anchors, Vector2 pointer, EntityId hover, float deltaSeconds,
            int screenHeight, bool autoOpen = true)
        {
            _clock += deltaSeconds;
            _screenHeight = Math.Max(1, screenHeight);
            bool overBox = Contains(pointer);
            if (autoOpen && !hover.IsNone && hover == _resting && !overBox)
            {
                _restingFor += deltaSeconds;
                if (_restingFor >= _style.HoverSeconds && !IsOpen(hover))
                {
                    TryOpen(world, viewer, hover);
                }
            }
            else
            {
                _resting = overBox ? EntityId.None : hover;
                _restingFor = 0f;
            }

            CellCoord? post = overBox || !hover.IsNone ? null : HoverPost;
            if (autoOpen && post.HasValue && _restingPost == post)
            {
                _restingPostFor += deltaSeconds;
                if (_restingPostFor >= _style.HoverSeconds && !IsPostOpen(post.Value))
                {
                    TryOpenPost(post.Value);
                }
            }
            else
            {
                _restingPost = post;
                _restingPostFor = 0f;
            }

            if (world != null)
            {
                KeepAutoPopups(world, viewer, deltaSeconds);
                KeepTrainingPopups(world, viewer);
            }

            bool blink = Blink();
            foreach (Popup popup in _popups)
            {
                if (!popup.Active)
                {
                    continue;
                }

                if (popup.Post)
                {
                    // Kind 10: the marker must still stand; its guard is re-read every frame.
                    if (world == null || GuardPosts == null || !GuardPosts.Has(popup.Cell) || !GuardPosts.TryAnchor(popup.Cell, out popup.Anchor, out popup.Hidden))
                    {
                        popup.Active = false;
                        continue;
                    }

                    popup.Info = GuardPointQuery.ReadPopup(world, viewer, popup.Cell, popup.SlotIds);
                }
                else if (world == null || anchors == null || !Read(world, viewer, popup, deltaSeconds)
                    || !anchors.TryAnchor(popup.Target, out popup.Anchor, out popup.Hidden))
                {
                    popup.Active = false;
                    continue;
                }

                // Behind the ground (beyond the horizon, behind a hill): kept, but not drawn nor pointed at through it.
                bool on = !popup.Hidden && popup.Measured && popup.Hit(pointer, _screenHeight);
                bool hovered = popup.Post ? HoverPost == popup.Cell : popup.Target == hover;
                if ((on || hovered) && !popup.Life.IsClosing)
                {
                    popup.Life.Refresh();
                }

                popup.Life.Advance(deltaSeconds);
                if (popup.Life.IsGone)
                {
                    popup.Active = false;
                    continue;
                }

                if (!popup.Hidden)
                {
                    Lay(world, popup, pointer, on, blink);
                }
            }
        }

        // What the popup shows now; false when its thing has none any more. A site's popup keeps the people it showed while
        // some of them are being counted again: they would blink.
        private bool Read(IWorldView world, TribeId viewer, Popup popup, float deltaSeconds)
        {
            if (!ThingInfoQuery.TryRead(world, popup.Target, viewer, _scratch, out ThingInfo info))
            {
                return false;
            }

            if (popup.Auto && info.Filled < popup.Info.Filled && popup.Missing < RecountSeconds)
            {
                popup.Missing += deltaSeconds;
                info.Filled = popup.Info.Filled;
            }
            else
            {
                popup.Missing = 0f;
                Array.Copy(_scratch, popup.SlotIds, popup.SlotIds.Length);
            }

            popup.Info = info;
            return true;
        }

        // The worship auto popup: while the viewer's people are counted at a site (a stone head, totem, obelisk, gargoyle or
        // the vault), its popup opens by itself and keeps its hold; once nobody of the viewer's worships there its hold runs
        // out. Not at once: people told again to worship are not counted for a turn, and the popup would blink. Sites are few:
        // a scan of the bound triggers.
        private void KeepAutoPopups(IWorldView world, TribeId viewer, float deltaSeconds)
        {
            Populous.Simulation.Worship.ISiteBindingsView sites = world.SiteBindings;
            for (int t = 0; t < sites.Count; t++)
            {
                EntityId site = sites.SiteOf(t);
                if (site.IsNone)
                {
                    continue;
                }

                bool worship = sites.Counted(t, viewer, false) > 0;
                Popup open = Find(site);
                if (worship)
                {
                    if (open == null && ThingInfoQuery.TryRead(world, site, viewer, _scratch, out _))
                    {
                        Open(site, true);
                        open = Find(site);
                    }

                    if (open != null)
                    {
                        open.Auto = true;
                        open.Uncounted = 0f;
                        open.Life.Refresh();
                    }
                }
                else if (open != null && open.Auto)
                {
                    open.Uncounted += deltaSeconds;
                    open.Auto = open.Uncounted < RecountSeconds;
                }
            }
        }

        // The training auto popup: an own training building's popup opens by itself while it works and fades out when it stops.
        private void KeepTrainingPopups(IWorldView world, TribeId viewer)
        {
            var buildings = world.Entities.Buildings;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (!buildings.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly BuildingData data = ref buildings.Read(slot);
                if (data.Owner != viewer || !world.Definitions.Building(data.Definition).Has(Populous.Data.Definitions.BuildingRoles.Training))
                {
                    continue;
                }

                EntityId building = buildings.IdAt(slot);
                Popup open = Find(building);
                if (data.TrainingWorking)
                {
                    if (open == null && ThingInfoQuery.TryRead(world, building, viewer, _scratch, out _))
                    {
                        Open(building, true);
                        open = Find(building);
                    }

                    if (open != null)
                    {
                        open.Auto = true;
                        open.Life.Refresh();
                    }
                }
                else if (open != null && open.Auto)
                {
                    open.Auto = false;
                    open.Life.Close();
                }
            }
        }

        private static bool IsExempt(Popup popup) =>
            popup.Auto || popup.Info.Kind == ThingInfoKind.Worship || popup.Info.Kind == ThingInfoKind.Vault;

        private Popup Find(EntityId target)
        {
            foreach (Popup popup in _popups)
            {
                if (popup.Active && !popup.Post && popup.Target == target)
                {
                    return popup;
                }
            }

            return null;
        }

        /// <summary>True when <paramref name="pointer"/> (screen, y up) is on a showing popup's box.</summary>
        public bool Contains(Vector2 pointer)
        {
            foreach (Popup popup in _popups)
            {
                if (popup.Active && !popup.Hidden && popup.Measured && popup.Hit(pointer, _screenHeight))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// A click at <paramref name="pointer"/> (screen, y up) with button <paramref name="button"/> (0 left, 1 right): what
        /// it asks for (a slot, the house, the bare box or none when not on a popup).
        /// </summary>
        public ThingInfoClick Click(Vector2 pointer, int button)
        {
            for (int p = _popups.Length - 1; p >= 0; p--)
            {
                Popup popup = _popups[p];
                if (!popup.Active || popup.Hidden || !popup.Measured || !popup.Hit(pointer, _screenHeight))
                {
                    continue;
                }

                popup.Life.Refresh();
                popup.Local(pointer, _screenHeight, out int lx, out int ly);
                int hit = ThingInfoLayout.HitTest(new ReadOnlySpan<ThingInfoPart>(popup.Parts, 0, popup.PartCount), lx, ly);
                if (hit < 0)
                {
                    return new ThingInfoClick(ThingInfoClickKind.Box, popup.Target, EntityId.None);
                }

                ThingInfoPart part = popup.Parts[hit];
                if (part.Leave)
                {
                    // Only while the disembark point is valid, then sound 0x6a and action 96.
                    return button == 0 && !part.Greyed ? new ThingInfoClick(ThingInfoClickKind.LeaveVehicle, popup.Target, EntityId.None)
                        : new ThingInfoClick(ThingInfoClickKind.Box, popup.Target, EntityId.None);
                }

                if (part.House)
                {
                    popup.PressedAt = _clock;
                    return button == 0 ? new ThingInfoClick(ThingInfoClickKind.Dismantle, popup.Target, EntityId.None)
                        : new ThingInfoClick(ThingInfoClickKind.Box, popup.Target, EntityId.None);
                }

                if (part.Order > 0)
                {
                    // F13.8: the person popup's order row: a right click takes the camera to that order's place (and opens its
                    // building's popup); a left click does nothing.
                    return button == 1 ? new ThingInfoClick(ThingInfoClickKind.ShowOrder, popup.Target, part.Order - 1)
                        : new ThingInfoClick(ThingInfoClickKind.Box, popup.Target, EntityId.None);
                }

                EntityId unit = part.Slot >= 0 && part.Slot < popup.SlotIds.Length ? popup.SlotIds[part.Slot] : EntityId.None;
                if (popup.Post)
                {
                    // Right → the camera to him and his popup.
                    return button == 0 ? new ThingInfoClick(ThingInfoClickKind.SelectGuards, popup.Cell, unit)
                        : new ThingInfoClick(ThingInfoClickKind.FocusSlot, EntityId.None, unit);
                }

                return new ThingInfoClick(button == 0 ? ThingInfoClickKind.SelectSlot : ThingInfoClickKind.FocusSlot, popup.Target, unit);
            }

            return default;
        }

        /// <summary>
        /// The tooltip of the person slot under <paramref name="pointer"/> (screen, y up), by popup kind (lang00 0x358
        /// builders, 0x359 occupants, 0x35a guards, 0x35b worshippers); false when the pointer is on no slot.
        /// <paramref name="widget"/> names the popup's slot row.
        /// </summary>
        public bool TrySlotTooltip(Vector2 pointer, out TextKey key, out int widget)
        {
            key = default;
            widget = -1;
            for (int p = _popups.Length - 1; p >= 0; p--)
            {
                Popup popup = _popups[p];
                if (!popup.Active || popup.Hidden || !popup.Measured || !popup.Hit(pointer, _screenHeight))
                {
                    continue;
                }

                int text = SlotText(popup.Info.Kind);
                popup.Local(pointer, _screenHeight, out int lx, out int ly);
                for (int i = 0; text > 0 && i < popup.PartCount; i++)
                {
                    ThingInfoPart part = popup.Parts[i];
                    if (part.PersonSlot && lx >= part.X && ly >= part.Y && lx < part.X + part.W && ly < part.Y + part.H)
                    {
                        key = OriginalText.Id(text);
                        widget = 4000 + p;
                        return true;
                    }
                }

                return false;
            }

            return false;
        }

        // The slot row's text by kind: plans list builders; buildings, vehicles and the prison occupants; worship sites and the
        // vault worshippers (the vault is a building there, so its row reads occupants).
        private static int SlotText(ThingInfoKind kind)
        {
            switch (kind)
            {
                case ThingInfoKind.Plan:
                    return 0x358;
                case ThingInfoKind.Training:
                case ThingInfoKind.VehicleHut:
                case ThingInfoKind.Building:
                case ThingInfoKind.Vehicle:
                case ThingInfoKind.Vault:
                case ThingInfoKind.Prison:
                    return 0x359;
                case ThingInfoKind.GuardPost:
                    return 0x35a;
                case ThingInfoKind.Worship:
                    return 0x35b;
                default:
                    return 0;
            }
        }

        /// <summary>The order under <paramref name="pointer"/> on a person popup's order row (−1 none), and its person.</summary>
        public int HoveredOrder(Vector2 pointer, out EntityId person)
        {
            person = EntityId.None;
            for (int p = _popups.Length - 1; p >= 0; p--)
            {
                Popup popup = _popups[p];
                if (!popup.Active || popup.Hidden || !popup.Measured || !popup.Hit(pointer, _screenHeight))
                {
                    continue;
                }

                popup.Local(pointer, _screenHeight, out int lx, out int ly);
                int hit = ThingInfoLayout.HitTest(new ReadOnlySpan<ThingInfoPart>(popup.Parts, 0, popup.PartCount), lx, ly);
                if (hit >= 0 && popup.Parts[hit].Order > 0)
                {
                    person = popup.Target;
                    return popup.Parts[hit].Order - 1;
                }

                return -1;
            }

            return -1;
        }

        private bool Blink() => ((int)(_clock / Math.Max(0.01f, _style.BlinkSeconds)) & 1) != 0;

        private void Lay(IWorldView world, Popup popup, Vector2 pointer, bool on, bool blink)
        {
            int filled = Math.Min(popup.Info.Filled, Math.Min(popup.SlotIds.Length, _slotSprites.Length));
            for (int s = 0; s < filled; s++)
            {
                EntityId unit = popup.SlotIds[s];
                _slotSprites[s] = ThingInfoLayout.BraveSprite;
                _slotSelected[s] = false;
                if (world.Entities.Units.TryRead(unit, out int slot))
                {
                    _slotSprites[s] = PersonKey(world, world.Entities.Units.Read(slot).Definition);
                    _slotSelected[s] = world.Selection.IsSelected(unit);
                }
            }

            int hoverSlot = -1;
            int hoverOrder = -1;
            bool houseHover = false;
            if (on)
            {
                popup.Local(pointer, _screenHeight, out int lx, out int ly);
                int hit = ThingInfoLayout.HitTest(new ReadOnlySpan<ThingInfoPart>(popup.Parts, 0, popup.PartCount), lx, ly);
                if (hit >= 0)
                {
                    hoverSlot = popup.Parts[hit].Slot;
                    hoverOrder = popup.Parts[hit].Order - 1;
                    houseHover = popup.Parts[hit].House || popup.Parts[hit].Leave;
                }
            }

            int commands = 0;
            if (popup.Info.Commands > 0)
            {
                commands = ThingInfoQuery.Commands(world, popup.Target, _commands);
                for (int c = 0; c < Math.Max(1, commands); c++)
                {
                    int sprite = commands == 0 ? KeyOf(_style.IdleIcon) : CommandKey(_commands[c]);
                    _commandSprites[c] = sprite;
                    _commandWidths[c] = WidthOf(sprite, ThingInfoLayout.CommandCell);
                }

                commands = Math.Max(1, commands); // the idle icon alone
            }

            bool pressed = houseHover && _clock - popup.PressedAt < _style.PressSeconds;
            popup.PartCount = ThingInfoLayout.Build(in popup.Info, new ReadOnlySpan<int>(_slotSprites, 0, filled),
                new ReadOnlySpan<bool>(_slotSelected, 0, filled), new ReadOnlySpan<int>(_commandSprites, 0, commands),
                new ReadOnlySpan<int>(_commandWidths, 0, commands), hoverSlot, houseHover, pressed, blink, popup.Parts, out int width,
                out int height, hoverOrder);
            popup.W = width;
            popup.H = height;

            // The stalk's tip on the anchor: x = sx − W / 2, y = sy − H (screen y goes down here). No screen clamping.
            popup.Scale = Scale;
            popup.X = Mathf.RoundToInt(popup.Anchor.x - (width * Scale / 2f));
            popup.Y = Mathf.RoundToInt(_screenHeight - popup.Anchor.y - (height * Scale));
            popup.Measured = true;
        }

        /// <summary>The size of sprite key <paramref name="key"/> in popup pixels (the atlas's), or (fallback, fallback).</summary>
        public Vector2Int SizeOf(int key, int fallback)
        {
            string name = SpriteName(key);
            if (Atlas == null || name == null || !Atlas.Has(name))
            {
                return new Vector2Int(fallback, fallback);
            }

            Vector2 size = Atlas.SizeOf(name);
            return new Vector2Int(Mathf.RoundToInt(size.x), Mathf.RoundToInt(size.y));
        }

        private int WidthOf(int key, int fallback) => SizeOf(key, fallback).x;

        // The key of the icon named name (HfxSprites.Info's names; in the atlas under HudSprites.InfoPrefix).
        private int KeyOf(string name)
        {
            if (_keys.TryGetValue(name, out int key))
            {
                return key;
            }

            key = _names.Count;
            _names.Add(SpritePrefix + name);
            _keys[name] = key;
            return key;
        }

        private void Fixed(ThingInfoIcon icon, string name)
        {
            while (_names.Count <= (int)ThingInfoIcon.FirstDynamic)
            {
                _names.Add(null);
            }

            _names[(int)icon] = SpritePrefix + name;
            _keys[name] = (int)icon;
        }

        // The icon key of a person type, its name built once per type.
        private int PersonKey(IWorldView world, DefinitionIndex definition)
        {
            if (!_personKeys.TryGetValue(definition, out int key))
            {
                key = KeyOf("person-" + world.Definitions.Unit(definition).Id);
                _personKeys[definition] = key;
            }

            return key;
        }

        // The icon of an order, looked up in the style's data (no list per kind here).
        private int CommandKey(ThingInfoOrder order)
        {
            OrderIcon[] icons = _style.OrderIcons;
            for (int i = 0; icons != null && i < icons.Length; i++)
            {
                if (icons[i] != null && icons[i].Kind == order.Kind)
                {
                    bool alternate = order.Alternate && !string.IsNullOrEmpty(icons[i].AlternateIcon);
                    return KeyOf(alternate ? icons[i].AlternateIcon : icons[i].Icon);
                }
            }

            return KeyOf(_style.UnknownOrderIcon);
        }

        private sealed class Popup
        {
            public readonly EntityId[] SlotIds = new EntityId[64];
            public float Scale = 1f;
            public readonly ThingInfoPart[] Parts = new ThingInfoPart[ThingInfoLayout.MaxParts];
            public bool Active;
            public bool Measured;
            public EntityId Target;
            public ThingInfo Info;
            public ThingInfoLife Life;
            public Vector2 Anchor;
            public bool Hidden; // the anchor is behind the drawn ground this frame: not drawn, not hit
            public int Pattern;
            public int PartCount;
            public int X;
            public int Y;
            public int W;
            public int H;
            public float PressedAt = -1f;
            public bool Post; // a guard post marker's popup (kind 10): Cell, not Target
            public CellCoord Cell;
            public bool Auto; // opened by itself (local worshippers at a site): kept while they worship, not closed by its group
            public float Uncounted; // seconds since the last of them was counted
            public float Missing; // seconds since it last read as many people as it shows

            // The box without the stalk takes the pointer (screen y up → popup y down).
            public bool Hit(Vector2 pointer, int screenHeight)
            {
                Local(pointer, screenHeight, out int lx, out int ly);
                return lx >= 0 && ly >= 0 && lx < W && ly < H - ThingInfoLayout.StalkHeight;
            }

            public void Local(Vector2 pointer, int screenHeight, out int lx, out int ly)
            {
                lx = Mathf.FloorToInt((pointer.x - X) / Scale);
                ly = Mathf.FloorToInt((screenHeight - pointer.y - Y) / Scale);
            }
        }
    }
}
