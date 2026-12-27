using System;
using Populous.Core.Identity;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Spells;
using Populous.Simulation.Tribes;
using Populous.UI.Slots;
using Populous.UI.Slots.Sources;
using Populous.UI.Slots.Views;
using Populous.UI.Text;
using Populous.UI.Theme;
using TMPro;
using UnityEngine;

namespace Populous.UI.Hud.Spectator
{
    /// <summary>
    /// The spectator's tribe strip: while a match is watched (no human seat), a row of the level's tribes at the top of the 3D
    /// view, drawn with the HUD atlas (the panel block, the small frames, the side panel's colour boxes and count icons). Each
    /// cell shows the tribe's name, braves, soldiers, its shaman (alive, seconds to her rebirth, or lost), its charged spells
    /// as pips and its mana against the richest tribe; the most numerous tribe's name is gold, the watched tribe's cell sunken,
    /// the locked tribe's outlined and a defeated tribe's cell faded and empty. A press is only queued: the composition root
    /// takes it (<see cref="TakeChoice"/>) and locks the director and the panel to that tribe (the same tribe again frees
    /// them), so no bind happens inside the HUD's own tick. One mesh and a few labels on the live canvas, rebuilt only when
    /// what they show changes.
    /// </summary>
    public sealed class SpectatorTribeBar : IHudPresenter
    {
        private static readonly Color32 NameInk = new Color32(255, 255, 255, 255);
        private static readonly Color32 LeaderInk = new Color32(255, 227, 154, 255);
        private static readonly Color32 CountInk = new Color32(255, 227, 154, 255);
        private static readonly Color32 RebirthInk = new Color32(255, 176, 96, 255);
        private static readonly Color32 LostInk = new Color32(224, 64, 48, 255);
        private static readonly Color32 ManaWell = new Color32(42, 22, 4, 255);
        private static readonly Color32 ManaFill = new Color32(111, 208, 111, 255);
        private static readonly Color32 LockInk = new Color32(255, 255, 255, 255);

        private const string ShamanIcon = "info-person-shaman";
        private const int TurnsPerSecond = 12; // the original's game turns (TimeBase.Original): the rebirth countdown

        private readonly RectTransform _rect;
        private readonly SlotPageGraphic _graphic;
        private readonly SlotPageInput _input;
        private readonly TribeId[] _tribes = new TribeId[SpectatorBarLayout.MaxButtons];
        private readonly Cell[] _cells = new Cell[SpectatorBarLayout.MaxButtons];
        private readonly HudLabel[] _labels = new HudLabel[SpectatorBarLayout.MaxButtons * 4];
        private static readonly string BraveIcon = "count-" + FollowerSlotSource.RoleIcon(UnitRole.Brave);
        private static readonly string SoldierIcon = "count-" + FollowerSlotSource.RoleIcon(UnitRole.Warrior);
        private HudContext _context;
        private UiPointerGate _gate;
        private int _count;
        private TribeId _pending;
        private long _seen = long.MinValue;
        private int _seenScale = -1;
        private int _seenText = -1;
        private bool[] _braveTypes;
        private object _typesOf;

        /// <summary>A strip on <paramref name="live"/> (HudRoot.Layer(HudLayer.Live)), hidden until <see cref="Active"/>.</summary>
        public SpectatorTribeBar(RectTransform live)
        {
            var go = new GameObject("Spectator tribes", typeof(RectTransform));
            go.transform.SetParent(live, false);
            _rect = (RectTransform)go.transform;
            _rect.anchorMin = new Vector2(0f, 1f);
            _rect.anchorMax = new Vector2(0f, 1f);
            _rect.pivot = new Vector2(0f, 1f);
            _graphic = go.AddComponent<SlotPageGraphic>();
            _graphic.raycastTarget = true;
            _input = go.AddComponent<SlotPageInput>();
            go.SetActive(false);
        }

        /// <summary>True while the match is only watched: the strip shows (set by the composition root).</summary>
        public bool Active { get; set; }

        /// <summary>The names and tooltips (null: keys only).</summary>
        public SpectatorTexts Texts { get; set; }

        /// <summary>The tribe the director is locked to (outlined), Neutral when free (set by the composition root).</summary>
        public TribeId Locked { get; set; }

        /// <summary>Whether the strip is on screen now.</summary>
        public bool Shown => _rect.gameObject.activeSelf;

        /// <summary>Cells shown (the level's tribes).</summary>
        public int Count => _count;

        /// <summary>The tribe of cell <paramref name="index"/>.</summary>
        public TribeId TribeAt(int index) => (uint)index < (uint)_count ? _tribes[index] : default;

        /// <summary>What cell <paramref name="index"/> shows (tests).</summary>
        public Cell CellAt(int index) => (uint)index < (uint)_count ? _cells[index] : default;

        /// <summary>The strip's rect (tests).</summary>
        public RectTransform Rect => _rect;

        /// <summary>The graphic (tests).</summary>
        public SlotPageGraphic Graphic => _graphic;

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
                _gate?.Add(_rect); // a press on the strip never reaches the world
            }

            _pending = default;
            _seen = long.MinValue;
            _seenText = -1;
            _typesOf = null;
        }

        /// <inheritdoc/>
        public void Tick(double realTime)
        {
            IHudWorld world = _context?.World;
            bool show = Active && world != null && world.HasMatch;
            if (_rect.gameObject.activeSelf != show)
            {
                _rect.gameObject.SetActive(show);
                _seen = long.MinValue;
            }

            if (!show)
            {
                _pending = default;
                return;
            }

            Collect(world);
            Place();
            HandleInput(world);
            Draw(world);
        }

        /// <inheritdoc/>
        public void Unbind()
        {
            _context = null;
            _gate?.Remove(_rect);
            _gate = null;
            _pending = default;
            _count = 0;
            _graphic.SetAtlas(null);
            _rect.gameObject.SetActive(false);
        }

        /// <summary>The tribe last pressed (one still in play), once; false when none.</summary>
        public bool TakeChoice(out TribeId tribe)
        {
            tribe = _pending;
            _pending = default;
            return !tribe.IsNeutral;
        }

        /// <summary>
        /// Presses cell <paramref name="index"/> as the left button would: queues its tribe unless it is defeated. Returns
        /// whether a choice was queued.
        /// </summary>
        public bool Press(int index)
        {
            IHudWorld world = _context?.World;
            if (world == null || !world.HasMatch || (uint)index >= (uint)_count)
            {
                return false;
            }

            TribeId tribe = _tribes[index];
            if (world.Economy(tribe).Defeated)
            {
                return false;
            }

            _pending = tribe;
            _context.Sounds.Play(Populous.Data.Audio.UiSound.Click);
            return true;
        }

        /// <summary>
        /// The tooltip of the cell under the pointer: its tribe's numbers (<see cref="SpectatorTexts.StripTip"/>), or its name
        /// without texts; false when none.
        /// </summary>
        public bool TryGetTooltip(out string text, out int widget)
        {
            text = null;
            widget = -1;
            if (!Shown || !_input.Inside)
            {
                return false;
            }

            int hover = SpectatorBarLayout.HitTest(_input.Point, _count);
            if (hover < 0)
            {
                return false;
            }

            widget = hover;
            Cell c = _cells[hover];
            if (Texts == null)
            {
                text = SpectatorTexts.TribeKey(_tribes[hover]).ToString();
                return true;
            }

            if (_tipText == null || _tipCell.Differs(c) || _tipVersion != Texts.Version || _tipTribe != _tribes[hover])
            {
                _tipCell = c;
                _tipVersion = Texts.Version;
                _tipTribe = _tribes[hover];
                string format = Texts.Get(SpectatorTexts.StripTip);
                try
                {
                    _tipText = string.Format(System.Globalization.CultureInfo.InvariantCulture, format, Texts.Tribe(_tribes[hover]), c.Braves,
                        c.Soldiers, c.Buildings, c.Charged, c.Mana);
                }
                catch (FormatException)
                {
                    _tipText = format;
                }
            }

            text = _tipText;
            return true;
        }

        private string _tipText;
        private Cell _tipCell;
        private int _tipVersion;
        private TribeId _tipTribe;

        // The level's tribes by id (the HUD world keeps them for the whole level; the watched one included).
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

            FollowerCensus census = world.Census;
            if (census != null && !ReferenceEquals(census, _typesOf))
            {
                _typesOf = census;
                _braveTypes = new bool[census.TypeCount]; // once per match
                var units = world.View?.Definitions?.Source?.Units;
                for (int t = 0; t < census.TypeCount; t++)
                {
                    int u = census.TypeAt(t).Value;
                    _braveTypes[t] = units != null && u < units.Count && units[u].Role == UnitRole.Brave;
                }
            }

            ISpellBookView book = world.Spells;
            IShamanLifeView shamans = world.View?.ShamanLife;
            int richest = 1;
            int leader = -1;
            for (int i = 0; i < _count; i++)
            {
                TribeId tribe = _tribes[i];
                ref readonly TribeEconomyState economy = ref world.Economy(tribe);
                var c = new Cell { Defeated = economy.Defeated, Buildings = economy.Buildings, Mana = economy.Mana };
                if (census != null)
                {
                    for (int t = 0; t < census.TypeCount; t++)
                    {
                        int n = FollowerSlotSource.TypeTotal(census, tribe, t);
                        if (_braveTypes[t])
                        {
                            c.Braves += n;
                        }
                        else
                        {
                            c.Soldiers += n;
                        }
                    }
                }

                for (int s = 0; book != null && s < book.SpellCount; s++)
                {
                    c.Charged += book.State(tribe, s).Shots;
                }

                if (economy.ShamanLost)
                {
                    c.Shaman = ShamanState.Lost;
                }
                else if (shamans != null && !shamans.ShamanOf(tribe).IsNone)
                {
                    c.Shaman = ShamanState.Alive;
                }
                else
                {
                    int turns = shamans != null ? shamans.Countdown(tribe) : -1;
                    c.Shaman = turns >= 0 ? ShamanState.Reborn : ShamanState.Lost;
                    c.RebirthSeconds = turns >= 0 ? (turns + TurnsPerSecond - 1) / TurnsPerSecond : 0;
                }

                richest = Math.Max(richest, c.Mana);
                if (!c.Defeated && (leader < 0 || c.Braves + c.Soldiers > _cells[leader].Braves + _cells[leader].Soldiers))
                {
                    leader = i;
                }

                _cells[i] = c;
            }

            for (int i = 0; i < _count; i++)
            {
                _cells[i].ManaPerMille = (int)((long)_cells[i].Mana * 1000 / richest);
                _cells[i].Leader = i == leader;
            }
        }

        // Centred over the 3D view, a few pixels under the top edge; moved only when the scale, screen or panel changed.
        private void Place()
        {
            HudScaler scale = _context.Scale;
            Vector2Int size = SpectatorBarLayout.Size(_count);
            int version = scale != null ? scale.Version : 0;
            if (version == _seenScale && _rect.sizeDelta == (Vector2)size)
            {
                return;
            }

            _seenScale = version;
            float screen = scale != null ? scale.VirtualSize.x : HudScaler.VirtualWidth;
            float panel = scale != null ? scale.PanelWidthPixels / Mathf.Max(0.01f, scale.Scale) : 0f;
            _rect.sizeDelta = size;
            _rect.anchoredPosition = new Vector2(SpectatorBarLayout.Left(screen, panel, size.x), -SpectatorBarLayout.Top);
            _seen = long.MinValue;
        }

        private void HandleInput(IHudWorld world)
        {
            if (!_input.Take(out Vector2Int point, out SlotAction action, out _) || (action & SlotAction.Primary) == 0)
            {
                return;
            }

            Press(SpectatorBarLayout.HitTest(point, _count));
        }

        private void Draw(IHudWorld world)
        {
            int hover = _input.Inside ? SpectatorBarLayout.HitTest(_input.Point, _count) : -1;
            int held = _input.Held ? hover : -1;
            int watched = -1;
            int locked = -1;
            for (int i = 0; i < _count; i++)
            {
                if (_tribes[i] == world.LocalTribe)
                {
                    watched = i;
                }

                if (_tribes[i] == Locked)
                {
                    locked = i;
                }
            }

            // Everything the mesh and the labels show in one number: redraw only when it moves.
            long print = _count;
            for (int i = 0; i < _count; i++)
            {
                print = (print * 31) + _tribes[i].Raw;
                print = (print * 31) + _cells[i].Print();
            }

            print = (print * 11) + watched + 1;
            print = (print * 11) + locked + 1;
            print = (print * 11) + hover + 1;
            print = (print * 11) + held + 1;
            int textVersion = Texts != null ? Texts.Version : 0;
            if (print == _seen && textVersion == _seenText)
            {
                return;
            }

            _seen = print;
            _seenText = textVersion;
            _graphic.Begin();
            Vector2Int size = SpectatorBarLayout.Size(_count);
            _graphic.AddFrame(HudPieces.PanelBlock, new RectInt(0, 0, size.x, size.y), half: true);
            TMP_FontAsset font = _context.Theme != null ? _context.Theme.Font : null;
            for (int i = 0; i < SpectatorBarLayout.MaxButtons; i++)
            {
                bool on = i < _count;
                Cell c = on ? _cells[i] : default;
                bool fallen = on && c.Defeated;
                Labels(i, font, on && !fallen);
                if (!on)
                {
                    continue;
                }

                bool lit = i == hover && !fallen && i != watched;
                string frame = i == watched || (i == held && !fallen) ? HudPieces.SmallFrameHeld : lit ? HudPieces.SmallFrameHover : HudPieces.SmallFrame;
                RectInt cell = SpectatorBarLayout.Button(i);
                _graphic.AddFrame(frame, cell, fallen ? SlotModel.GhostAlpha : (byte)255);
                if (i == locked)
                {
                    Outline(cell);
                }

                if (fallen)
                {
                    continue;
                }

                string box = HudPieces.TribeBox(_tribes[i].Raw);
                _graphic.AddFrame(lit || i == watched ? box + "-hover" : box, SpectatorBarLayout.Box(i));
                for (int p = 0; p < Math.Min(SpectatorBarLayout.MaxPips, c.Charged); p++)
                {
                    _graphic.AddIcon(HudPieces.Pips[0], SpectatorBarLayout.Pip(i, p));
                }

                _graphic.AddIcon(BraveIcon, SpectatorBarLayout.Icon(i, 0));
                _graphic.AddIcon(SoldierIcon, SpectatorBarLayout.Icon(i, 1));
                if (c.Shaman != ShamanState.Lost)
                {
                    _graphic.AddIcon(ShamanIcon, SpectatorBarLayout.Icon(i, 2), c.Shaman == ShamanState.Alive ? (byte)255 : SlotModel.GhostAlpha);
                }

                RectInt mana = SpectatorBarLayout.Mana(i);
                _graphic.AddFill(mana, ManaWell);
                _graphic.AddFill(new RectInt(mana.x, mana.y, mana.width * c.ManaPerMille / 1000, mana.height), ManaFill);
                Fill(i, c);
            }

            _graphic.Commit(true);
        }

        private void Outline(RectInt r)
        {
            _graphic.AddFill(new RectInt(r.x, r.y, r.width, 1), LockInk);
            _graphic.AddFill(new RectInt(r.x, r.yMax - 1, r.width, 1), LockInk);
            _graphic.AddFill(new RectInt(r.x, r.y, 1, r.height), LockInk);
            _graphic.AddFill(new RectInt(r.xMax - 1, r.y, 1, r.height), LockInk);
        }

        // Four labels per cell: name, braves, soldiers, the shaman's state.
        private void Labels(int cell, TMP_FontAsset font, bool shown)
        {
            for (int k = 0; k < 4; k++)
            {
                ref HudLabel label = ref _labels[(cell * 4) + k];
                if (label == null)
                {
                    if (!shown)
                    {
                        continue;
                    }

                    label = new HudLabel(_rect, k == 0 ? "Name" : "Count", 7f, k == 0 ? NameInk : CountInk,
                        k == 0 ? TextAlignmentOptions.TopLeft : TextAlignmentOptions.TopLeft);
                    label.Place(k == 0 ? SpectatorBarLayout.Name(cell) : SpectatorBarLayout.Count(cell, k - 1));
                }

                label.Font(font);
                label.Show(shown);
            }
        }

        private void Fill(int i, in Cell c)
        {
            HudLabel name = _labels[i * 4];
            name.Set(Texts != null ? Texts.Tribe(_tribes[i]) : _tribes[i].Raw.ToString(System.Globalization.CultureInfo.InvariantCulture));
            name.Colour(c.Leader ? LeaderInk : NameInk);
            _labels[(i * 4) + 1].Set(c.Braves);
            _labels[(i * 4) + 2].Set(c.Soldiers);
            HudLabel shaman = _labels[(i * 4) + 3];
            if (c.Shaman == ShamanState.Reborn)
            {
                shaman.Colour(RebirthInk);
                shaman.Set(c.RebirthSeconds);
                shaman.Show(true);
            }
            else if (c.Shaman == ShamanState.Lost)
            {
                shaman.Colour(LostInk);
                shaman.Set("\u00d7");
                shaman.Show(true);
            }
            else
            {
                shaman.Show(false);
            }
        }

        /// <summary>A tribe's shaman as the strip shows her.</summary>
        public enum ShamanState : byte
        {
            /// <summary>On the map.</summary>
            Alive = 0,

            /// <summary>Dead, coming back in <see cref="Cell.RebirthSeconds"/>.</summary>
            Reborn = 1,

            /// <summary>Gone for good (no reincarnation site, or none yet).</summary>
            Lost = 2,
        }

        /// <summary>What one cell shows.</summary>
        public struct Cell
        {
            /// <summary>The tribe is out.</summary>
            public bool Defeated;

            /// <summary>Braves (every bucket but selected).</summary>
            public int Braves;

            /// <summary>Every other follower type.</summary>
            public int Soldiers;

            /// <summary>Finished buildings.</summary>
            public int Buildings;

            /// <summary>Charged spell shots (bonus ones included).</summary>
            public int Charged;

            /// <summary>Mana now.</summary>
            public int Mana;

            /// <summary>Mana against the richest tribe of the level, ‰ (the bar's length).</summary>
            public int ManaPerMille;

            /// <summary>The shaman.</summary>
            public ShamanState Shaman;

            /// <summary>Seconds of game time before her rebirth (with <see cref="ShamanState.Reborn"/>).</summary>
            public int RebirthSeconds;

            /// <summary>The most numerous tribe still in play.</summary>
            public bool Leader;

            internal long Print()
            {
                long p = Defeated ? 1 : 0;
                p = (p * 1009) + Braves;
                p = (p * 1009) + Soldiers;
                p = (p * 37) + Math.Min(Charged, SpectatorBarLayout.MaxPips);
                p = (p * 1009) + ManaPerMille;
                p = (p * 3) + (int)Shaman;
                p = (p * 61) + RebirthSeconds;
                int leader = Leader ? 1 : 0;
                p = (p * 2) + leader;
                return p;
            }

            internal bool Differs(in Cell other) =>
                Braves != other.Braves || Soldiers != other.Soldiers || Buildings != other.Buildings || Charged != other.Charged || Mana != other.Mana;
        }
    }
}
