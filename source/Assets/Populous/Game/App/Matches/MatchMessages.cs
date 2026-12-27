using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Data.Timing;
using Populous.Data.Ui;
using Populous.Presentation.Cameras;
using Populous.Simulation;
using Populous.Simulation.Combat;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Messages;
using Populous.Simulation.Spells;
using Populous.Simulation.Visibility;
using Populous.Simulation.Worship;
using Populous.UI.Hud;
using Populous.UI.Menus;
using Populous.UI.Messages;
using Populous.UI.Text;
using UnityEngine;
using EntityId = Populous.Core.Identity.EntityId;

namespace Populous.App.Matches
{
    /// <summary>
    /// The HUD messages of a match (plan F13.7): owns the <see cref="MessageQueue"/>, posts the engine's alerts from the
    /// simulation's events (fights 700 / preaching 716 through <see cref="FightAlertRule"/>, defeated tribes 720; spells and
    /// worship on cells the fog of war hides from the tribe are not told), ages it with the world, and turns clicks on the
    /// stack and the box into camera moves, deletions and the open box (pausing a single-player game).
    /// </summary>
    public sealed class MatchMessages : ISimEventListener, IMatchSavePart, IDisposable
    {
        private readonly MessagePresenter _stack;
        private ScreenHost _menus;
        private int _boxSerial;
        private int _lastBoxSerial; // Backspace opens it again
        private MessageFlags _boxFlags;
        private string _boxText = string.Empty;
        private readonly ITextSource _text;
        private IWorldView _world;
        private MapMetrics _metrics;
        private TribeId _local;
        private ICameraGoTo _camera;
        private long _tick = -1;
        private int _hoverSerial;
        private WorldCoord? _panTarget;
        private readonly bool[] _ownShamanHinted = new bool[TribeId.MaxTribes + 1];
        private readonly bool[] _shamanKillHinted = new bool[TribeId.MaxTribes + 1];
        private readonly int[] _gargoyleStep = new int[TribeId.MaxTribes + 1]; // last milestone posted per tribe (0 none, 1-3)
        private int _gargoyleTrigger = -2; // -2 not looked for yet, -1 none
        private readonly MessageKinds _kinds;
        private readonly MessageQueue _single;
        private readonly MessageQueue[] _tribeQueues = new MessageQueue[TribeId.MaxTribes + 1];
        private MessageQueue _queue;
        private IWorldView _keptWorld;

        // The tribe and queue the alert rules post for (the local one, or each tribe in turn with PerTribe).
        private TribeId _ruleLocal;
        private MessageQueue _ruleQueue;

        /// <summary>Messages on <paramref name="root"/>'s message and popup layers, texts from <paramref name="text"/>.</summary>
        public MatchMessages(HudRoot root, MessageKinds kinds, ITextSource text)
        {
            _kinds = kinds ?? throw new ArgumentNullException(nameof(kinds));
            _single = new MessageQueue(kinds);
            _queue = _single;
            _text = text;
            _stack = new MessagePresenter(root.Layer(HudLayer.Messages)) { Queue = _queue };
            root.Add(_stack);
        }

        /// <summary>
        /// What the box's rich text looks up (F13.11.6); with <see cref="Menus"/> set, <see cref="BoxText"/> formats with it and
        /// the menus' icons.
        /// </summary>
        public IRichTextContext RichContext
        {
            get => _richContext;
            set
            {
                _richContext = value;
                BoxText = null; // made again with it at the next open
            }
        }

        private IRichTextContext _richContext;

        /// <summary>Turns the box's text (our tags, F13.11.6) into TMP rich text when it opens; null: shown as it is.</summary>
        public RichText BoxText { get; set; }

        /// <summary>The interface's sounds (click, return zoom); silent by default.</summary>
        public Populous.UI.Audio.IUiSound Sounds { get; set; } = Populous.UI.Audio.UiSoundPort.Silent;

        /// <summary>
        /// The queue shown (scripts and the console post here): the local tribe's; with <see cref="PerTribe"/> the watched
        /// tribe's, and it changes with it (<see cref="QueueChanged"/>).
        /// </summary>
        public MessageQueue Queue => _queue;

        /// <summary>
        /// Plan F19.7 Q13: a watched all-AI match keeps one queue per tribe, each fed by the alert rules as if that tribe were
        /// the player's; the stack shows the watched tribe's and swaps with it (a bind of the same world keeps every queue).
        /// Set before <see cref="Bind"/>.
        /// </summary>
        public bool PerTribe { get; set; }

        /// <summary>Raised when <see cref="Queue"/> is another queue (the scanner's and the globe's alert pings follow it).</summary>
        public event Action QueueChanged;

        /// <summary>The queue of <paramref name="tribe"/> with <see cref="PerTribe"/> (made on first use); the only one otherwise.</summary>
        public MessageQueue QueueOf(TribeId tribe)
        {
            if (!PerTribe || tribe.IsNeutral || tribe.Raw > TribeId.MaxTribes)
            {
                return _single;
            }

            MessageQueue q = _tribeQueues[tribe.Raw];
            if (q == null)
            {
                q = new MessageQueue(_kinds);
                if (_world != null)
                {
                    q.SetPace(new TickConverter(TimeBase.Original, _world.Rate));
                }

                _tribeQueues[tribe.Raw] = q;
            }

            return q;
        }

        /// <summary>The icon stack.</summary>
        public MessagePresenter Stack => _stack;

        /// <summary>When the located alerts came (the scanner's and the globe's arrival pulse, E7).</summary>
        public MessageArrivals Arrivals { get; } = new MessageArrivals();

        /// <summary>The open box.</summary>
        /// <summary>The serial of the message open in the <c>message</c> screen, 0 none.</summary>
        public int OpenSerial => _boxSerial != 0 && _menus != null && _menus.Stack.IsOpen(MessageScreen) ? _boxSerial : 0;

        /// <summary>The menus showing the open message (the <c>message</c> dialog screen, F13.9a); null: messages do not open.</summary>
        public ScreenHost Menus
        {
            get => _menus;
            set
            {
                if (_menus == value)
                {
                    return;
                }

                CloseBox(false);
                Unregister();
                _menus = value;
                if (_menus != null)
                {
                    BoxText = null; // made with these menus' icons at the next open
                    _menus.Binding.RegisterText("message.text", () => _boxText);
                    _menus.Actions.RegisterCondition("message.deletable",
                        arg => (_boxFlags & MessageFlags.Deletable) != 0 && (_boxFlags & MessageFlags.DeleteOnClose) == 0 && (_boxFlags & MessageFlags.SaveExitBox) == 0);
                    _menus.Actions.RegisterCondition("message.saveExit", arg => (_boxFlags & MessageFlags.SaveExitBox) != 0);
                    _menus.Actions.Register("message.ok", (c, arg) => Press(MessageBoxButton.Ok));
                    _menus.Actions.Register("message.delete", (c, arg) => Press(MessageBoxButton.Delete));
                    _menus.Actions.Register("message.save", (c, arg) => Press(MessageBoxButton.Save));
                    _menus.Actions.Register("message.exit", (c, arg) => Press(MessageBoxButton.Exit));
                    _menus.Actions.Register(Populous.UI.Menus.TextView.LinkAction, (c, arg) => Link(arg));
                }
            }
        }

        /// <summary>Posts <paramref name="text"/> as an information message (plan F17.3 S.7: "quick save done" and the like).</summary>
        public void Notice(string text)
        {
            int kind = Queue.Kinds.IndexOf(MessageKindsIds.Information);
            if (kind < 0 || string.IsNullOrEmpty(text))
            {
                return;
            }

            MessagePost post = MessagePost.Empty;
            post.Text = text;
            post.Tribe = _local;
            Queue.Post(kind, post);
        }

        /// <summary>The message dialog's screen id.</summary>
        public const string MessageScreen = "message";

        /// <summary>Asks to save (the end-of-level box).</summary>
        public Action SaveRequested { get; set; }

        /// <summary>Asks to leave (the end-of-level box).</summary>
        public Action ExitRequested { get; set; }

        /// <summary>
        /// Starts a match: <paramref name="world"/> seen by <paramref name="local"/>, the camera moved by clicks (on the map or
        /// out of the World View, F13.11.5).
        /// </summary>
        public void Bind(IWorldView world, TribeId local, ICameraGoTo camera)
        {
            bool keep = PerTribe && world != null && ReferenceEquals(world, _keptWorld); // only the watched tribe changed
            _world = world;
            _local = local;
            _camera = camera;
            _metrics = world != null ? world.Map.Metrics : default;
            _tick = world != null ? world.Tick : -1;
            if (!keep)
            {
                _gargoyleTrigger = -2;
                Array.Clear(_gargoyleStep, 0, _gargoyleStep.Length);
                Array.Clear(_ownShamanHinted, 0, _ownShamanHinted.Length);
                Array.Clear(_shamanKillHinted, 0, _shamanKillHinted.Length);
                Array.Clear(_tribeQueues, 0, _tribeQueues.Length);
                _single.Clear();
                _lastBoxSerial = 0;
                if (world != null)
                {
                    _single.SetPace(new TickConverter(TimeBase.Original, world.Rate)); // lifetimes are game turns
                }
            }

            _keptWorld = PerTribe ? world : null;
            Show(QueueOf(local));
        }

        // The stack, the hover and the box follow the queue shown.
        private void Show(MessageQueue queue)
        {
            if (ReferenceEquals(queue, _queue))
            {
                return;
            }

            CloseBox(false);
            _boxSerial = 0;
            _hoverSerial = 0;
            _tipCache = null;
            _panTarget = null;
            _queue = queue;
            _stack.Queue = queue;
            _stack.Settle();
            Arrivals.Reset();
            QueueChanged?.Invoke();
        }

        /// <summary>Stops: clears the queue and closes the box (with <see cref="PerTribe"/> the queues wait for a bind of the same world).</summary>
        public void Unbind()
        {
            CloseBox(false);
            _boxSerial = 0;
            if (!PerTribe)
            {
                _single.Clear();
            }

            _world = null;
            _camera = null;
        }

        /// <inheritdoc/>
        public string PartId => "messages";

        /// <inheritdoc/>
        /// <remarks>With <see cref="PerTribe"/> the shown queue is the document's own and every other tribe's goes in its <c>tribes</c>.</remarks>
        public byte[] Save()
        {
            MessageQueueSave save = Queue.Save();
            if (PerTribe)
            {
                save.Watched = _local.Raw;
                for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
                {
                    MessageQueue q = _tribeQueues[raw];
                    if (q != null && !ReferenceEquals(q, _queue))
                    {
                        save.Tribes.Add(new MessageQueueSave.TribeQueue { Tribe = raw, Queue = q.Save() });
                    }
                }
            }

            return MessageQueueSaveSerializer.ToBinary(save);
        }

        /// <inheritdoc/>
        /// <remarks>The open box is not kept; the icons come back at rest without sounds.</remarks>
        public void Load(ReadOnlySpan<byte> data)
        {
            MessageQueueSave save = MessageQueueSaveSerializer.FromBinary(data); // throws before anything changes
            CloseBox(false);
            _boxSerial = 0;
            _hoverSerial = 0;
            _tipCache = null;
            _panTarget = null;
            if (PerTribe)
            {
                for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
                {
                    _tribeQueues[raw]?.Clear(); // a tribe the save does not name has no messages
                }

                for (int i = 0; i < save.Tribes.Count; i++)
                {
                    QueueOf(TribeId.FromRaw(save.Tribes[i].Tribe)).Load(save.Tribes[i].Queue);
                }

                (save.Watched > 0 ? QueueOf(TribeId.FromRaw(save.Watched)) : Queue).Load(save);
                Show(QueueOf(_local)); // the bound tribe's queue on the stack (it may have been made just now)
            }
            else
            {
                Queue.Load(save); // a spectator's other tribes are left out
            }

            Arrivals.Reset(); // loaded alerts do not pulse
            _stack.Settle();
        }

        /// <inheritdoc/>
        public void OnEvents(ReadOnlySpan<SimEvent> events)
        {
            if (_world == null)
            {
                return;
            }

            if (!PerTribe)
            {
                _ruleLocal = _local;
                _ruleQueue = _single;
                Read(events);
                return;
            }

            // Q13: every tribe in play gets the alerts its player would get.
            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                TribeId tribe = TribeId.FromRaw(raw);
                if (tribe != _local && !_world.Tribes[tribe].InPlay)
                {
                    continue;
                }

                _ruleLocal = tribe;
                _ruleQueue = QueueOf(tribe);
                Read(events);
            }
        }

        private void Read(ReadOnlySpan<SimEvent> events)
        {
            for (int i = 0; i < events.Length; i++)
            {
                SimEvent e = events[i];
                ushort kind = e.Kind.Value;
                if (kind == Casting.Cast.Value)
                {
                    OnSpellCast(e);
                }
                else if (kind == SiteEvents.WorshipStarted.Value)
                {
                    OnWorship(e);
                }
                else if (kind == CombatEvents.FightStarted.Value)
                {
                    OnFight(e, 1, (ulong)e.B, (ulong)e.C);
                }
                else if (kind == CombatEvents.PreachListening.Value)
                {
                    OnFight(e, 2, (ulong)e.A, (ulong)e.B);
                }
                else if (kind == CombatEvents.ShotHit.Value)
                {
                    OnFight(e, 3, (ulong)e.A, (ulong)e.B); // the alert stands at the shooter
                }
                else if (kind == CombatEvents.TribeDefeated.Value)
                {
                    OnDefeated(e);
                }
                else if (kind == ShamanLife.Died.Value)
                {
                    OnShamanDied(e);
                }
            }
        }

        /// <summary>
        /// Once a frame: ages the queue by the world updates since the last call (none while paused), drops zoomed messages
        /// the camera left, and follows the pointer for the hover highlight and the tooltip (the tooltip service waits its 1 s).
        /// </summary>
        /// <param name="pointer">Screen pixels (y up); null when the pointer is elsewhere.</param>
        public void Update(Vector2? pointer)
        {
            Arrivals.Update(Queue, (long)(Time.realtimeSinceStartupAsDouble * 1000.0));
            if (_world != null)
            {
                long now = _world.Tick;
                if (_tick >= 0 && now > _tick)
                {
                    int turns = (int)Math.Min(int.MaxValue, now - _tick);
                    if (PerTribe)
                    {
                        for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
                        {
                            _tribeQueues[raw]?.Advance(turns); // the hidden stacks age too
                        }
                    }
                    else
                    {
                        _single.Advance(turns);
                    }
                }

                if (_tick >= 0 && now > _tick)
                {
                    GargoyleMilestones();
                }

                _tick = now;
                if (_camera != null && !_camera.InGlobe)
                {
                    // Not while the globe is up (the map camera waits there). A running zoom-to pan keeps the message it heads
                    // for.
                    if (!_camera.Panning)
                    {
                        _panTarget = null; // our zoom-to pan ended (or another pan took over)
                    }

                    Queue.CameraAt(CameraPoint(), _metrics, _panTarget);
                }
            }

            int serial = pointer.HasValue ? _stack.HitTest(pointer.Value) : 0;
            _stack.Hover(serial);
            _hoverSerial = serial;
            if (_boxSerial != 0 && (_menus == null || !_menus.Stack.IsOpen(MessageScreen)))
            {
                _boxSerial = 0; // closed by the menus (Esc, another screen): the stack shows it closed
                _stack.Open = 0;
            }

            if (_boxSerial != 0 && Queue.IndexOf(_boxSerial) < 0)
            {
                CloseBox(false);
            }
        }

        /// <summary>The tooltip text of the hovered icon once held 1 s (texts 954–960), null otherwise.</summary>
        public string Tooltip(out int widget)
        {
            widget = 0;
            if (_hoverSerial == 0 || !_stack.TryTooltip(_hoverSerial, out TextKey key))
            {
                return null;
            }

            widget = 3000 + _hoverSerial;
            string tip = _text?.Get(key);
            int i = Queue.IndexOf(_hoverSerial);
            if (tip == null || i < 0 || !Queue.Kinds[Queue[i].Kind].TooltipPreview)
            {
                return tip;
            }

            // E6 (plan F13.11.7b): the first line of its text and how long ago it came; rebuilt only when the second, the
            // message or the language changes (the tooltip asks every frame).
            Message m = Queue[i];
            int perSecond = _world != null ? Math.Max(1, _world.Rate.TicksPerSecond) : 1;
            int seconds = m.Age / perSecond;
            if (_tipCache != null && _tipSerial == m.Serial && _tipSeconds == seconds && _tipLanguage == _text.Version)
            {
                return _tipCache;
            }

            string raw = m.Text ?? (m.TextId >= 0 ? _text.Get(OriginalText.Id(m.TextId)) : null);
            string line = MessagePreview.FirstLine(raw, m.Args);
            string age = MessagePreview.Age(seconds, _text.Get(AgeNow), _text.Get(AgeSeconds), _text.Get(AgeMinutes));
            _tipSerial = m.Serial;
            _tipSeconds = seconds;
            _tipLanguage = _text.Version;
            _tipCache = line.Length > 0 ? tip + "\n" + line + "\n" + age : tip + "\n" + age;
            return _tipCache;
        }

        private string _tipCache;
        private int _tipSerial;
        private int _tipSeconds;
        private int _tipLanguage;

        private static readonly TextKey AgeNow = TextKey.Ui("ui.message.age.now");
        private static readonly TextKey AgeSeconds = TextKey.Ui("ui.message.age.seconds");
        private static readonly TextKey AgeMinutes = TextKey.Ui("ui.message.age.minutes");

        /// <summary>True when <paramref name="pointer"/> (screen px, y up) is on an icon or the open box: the world takes no click.</summary>
        public bool IsOver(Vector2 pointer) => _stack.HitTest(pointer) != 0;

        /// <summary>
        /// A click at <paramref name="pointer"/> (screen px, y up): on the box's buttons, or on an icon; true when it was
        /// taken.
        /// </summary>
        public bool Click(Vector2 pointer, int button, bool shift)
        {
            int serial = _stack.HitTest(pointer);
            if (serial == 0)
            {
                return false;
            }

            Sounds.Play(Populous.Data.Audio.UiSound.Click);
            ClickSerial(serial, button, shift);
            return true;
        }

        /// <summary>
        /// A click on the icon of <paramref name="serial"/>: closes its open box, or zooms / returns / opens / deletes as its
        /// kind says; the camera goes there through <see cref="ICameraGoTo"/> (on the map or out of the globe).
        /// </summary>
        internal void ClickSerial(int serial, int button, bool shift)
        {
            if (OpenSerial == serial)
            {
                CloseBox(true); // clicking the icon again closes it
                return;
            }

            if (_camera != null && !_camera.Ready)
            {
                return; // the World View is coming or going: the original takes no clicks then (nothing is used up)
            }

            int index = Queue.IndexOf(serial);
            if (index < 0)
            {
                return; // its icon went this frame (evicted by a new message): the click is the stack's, nothing more
            }

            Message m = Queue[index];
            WorldCoord camera = CameraPoint();
            int angle = CameraAngle();
            MessageClickResult r = Queue.Click(serial, button == 0 ? MessageButton.Left : MessageButton.Right, shift, camera, angle);
            if ((r & MessageClickResult.Return) != 0 || (r & MessageClickResult.Zoom) != 0)
            {
                index = Queue.IndexOf(serial);
                if (index >= 0)
                {
                    m = Queue[index]; // the way back may have been set by this zoom
                }
            }

            if ((r & MessageClickResult.Return) != 0)
            {
                MoveCamera(m.ReturnCamera, m.ReturnAngle);
            }
            else if ((r & MessageClickResult.Zoom) != 0)
            {
                MoveCamera(m.Location, -1);
            }

            if ((r & MessageClickResult.OpenText) != 0 && (r & MessageClickResult.Deleted) == 0)
            {
                OpenBox(m);
            }
        }

        /// <summary>
        /// Opens again the last message box opened (Backspace); false when a box is up or that message is gone.
        /// </summary>
        public bool ReopenLast()
        {
            if (_lastBoxSerial == 0 || OpenSerial != 0)
            {
                return false;
            }

            int i = Queue.IndexOf(_lastBoxSerial);
            if (i < 0)
            {
                return false;
            }

            OpenBox(Queue[i]);
            return true;
        }

        /// <summary>Opens the box of message <paramref name="serial"/> (scripts' open-on-creation, the console).</summary>
        public void Open(int serial)
        {
            int i = Queue.IndexOf(serial);
            if (i >= 0)
            {
                OpenBox(Queue[i]);
            }
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            Unbind();
            Menus = null;
        }

        private void OpenBox(in Message m)
        {
            if (_menus == null)
            {
                return;
            }

            string raw = m.Text ?? (m.TextId >= 0 && _text != null ? _text.Get(OriginalText.Id(m.TextId)) : string.Empty);
            if (BoxText == null && _richContext != null)
            {
                ScreenHost host = _menus;
                BoxText = new RichText(_richContext, name => host.Look.Icons.Ensure(name));
            }

            _boxText = BoxText != null ? BoxText.Format(raw, m.Args) : raw; // at open time: the language and the keys of now
            _boxFlags = m.Flags;
            _menus.CloseNow(MessageScreen);
            _boxSerial = m.Serial;
            _lastBoxSerial = m.Serial;
            _menus.Open(MessageScreen, m.Serial.ToString(System.Globalization.CultureInfo.InvariantCulture), IconRect(m.Serial));
            _stack.Open = m.Serial;
        }

        private void Press(MessageBoxButton button)
        {
            int serial = _boxSerial;
            switch (button)
            {
                case MessageBoxButton.Delete:
                    CloseBox(true);
                    Queue.Delete(serial);
                    break;
                case MessageBoxButton.Save:
                    SaveRequested?.Invoke();
                    break;
                case MessageBoxButton.Exit:
                    CloseBox(true);
                    ExitRequested?.Invoke();
                    break;
                default:
                    int i = Queue.IndexOf(serial);
                    CloseBox(true);
                    if (i >= 0)
                    {
                        // OK: zoom if the kind says, delete if the kind says.
                        Message m = Queue[i];
                        if ((m.Flags & MessageFlags.ZoomOnClose) != 0 && m.HasLocation && (_camera == null || _camera.Ready))
                        {
                            Queue.Zoomed(serial, CameraPoint(), CameraAngle());
                            MoveCamera(m.Location, -1);
                        }

                        if ((m.Flags & MessageFlags.DeleteOnClose) != 0)
                        {
                            Queue.Delete(serial);
                        }
                    }

                    break;
            }
        }

        // A <goto=x,z> link of the open box (F13.11.6): the box closes and the camera goes to the cell's centre.
        private void Link(string id)
        {
            if (!RichText.TryGoto(id, out int x, out int z) || _camera == null || !_camera.Ready)
            {
                return;
            }

            CloseBox(true);
            int mask = _metrics.CellMask;
            MoveCamera(WorldCoord.FromUnits(((x & mask) << MapMetrics.UnitsPerCellShift) + (MapMetrics.UnitsPerCell / 2),
                ((z & mask) << MapMetrics.UnitsPerCellShift) + (MapMetrics.UnitsPerCell / 2)), -1);
        }

        private void CloseBox(bool animate)
        {
            if (_boxSerial == 0)
            {
                return;
            }

            if (_menus != null)
            {
                if (animate)
                {
                    _menus.Close(MessageScreen, IconRect(_boxSerial)); // the slab shrinks back into its icon
                }
                else
                {
                    _menus.CloseNow(MessageScreen);
                }
            }

            _boxSerial = 0;
            _stack.Open = 0;
        }

        private void Unregister()
        {
            if (_menus == null)
            {
                return;
            }

            _menus.Binding.RemovePrefix("message.");
            foreach (string id in new[] { "message.deletable", "message.saveExit", "message.ok", "message.delete", "message.save", "message.exit",
                Populous.UI.Menus.TextView.LinkAction })
            {
                _menus.Actions.Unregister(id);
            }
        }

        private void OnSpellCast(in SimEvent e)
        {
            TribeId caster = Tribe(e.A);
            int spell = (int)e.B;
            IReadOnlyList<SpellDefinition> spells = _world.Definitions?.Source?.Spells;
            if (caster == _ruleLocal || caster.IsNeutral || spells == null || spell < 0 || spell >= spells.Count || !spells[spell].Announce)
            {
                return;
            }

            int kind = _ruleQueue.Kinds.IndexOf(MessageKindsIds.Spell);
            WorldCoord target = WorldCoord.FromRaw((int)e.C, (int)e.D);
            if (kind < 0 || !_world.Visibility.ShowsOf(_ruleLocal, caster, target))
            {
                return;
            }

            MessagePost post = MessagePost.Empty;
            post.Location = target;
            post.Spell = spell;
            post.Tribe = caster;
            post.Lifetime = spells[spell].AnnounceTurns;
            SetCamera(ref post);
            _ruleQueue.Post(kind, post);
        }

        private void OnWorship(in SimEvent e)
        {
            TribeId leader = Tribe(e.B);
            int kind = _ruleQueue.Kinds.IndexOf(MessageKindsIds.Worship);
            if (leader == _ruleLocal || leader.IsNeutral || kind < 0)
            {
                return;
            }

            EntityId site = _world.SiteBindings != null ? _world.SiteBindings.SiteOf((int)e.A) : EntityId.None;
            MessagePost post = MessagePost.Empty;
            if (TryPosition(site, out WorldCoord at, out _))
            {
                if (!_world.Visibility.ShowsOf(_ruleLocal, leader, at))
                {
                    return;
                }

                post.Location = at;
                SetCamera(ref post);
            }

            post.Tribe = leader;
            _ruleQueue.Post(kind, post);
        }

        private void OnFight(in SimEvent e, int group, ulong first, ulong second)
        {
            if (!EntityId.TryFromRaw(first, out EntityId a) || !EntityId.TryFromRaw(second, out EntityId b)
                || !TryPosition(a, out WorldCoord at, out TribeId ta) || !TryPosition(b, out WorldCoord atB, out TribeId tb))
            {
                return;
            }

            if (!_world.Visibility.ShowsOf(_ruleLocal, ta, at))
            {
                at = atB; // a shooter in the fog: the alert stands at who it hit, not at its hiding place
            }

            FightAlertRule.TryPost(_ruleQueue, _metrics, _ruleLocal, ta, tb, group, at, CameraPoint(), CameraAngle());
        }

        private void OnDefeated(in SimEvent e)
        {
            int kind = _ruleQueue.Kinds.IndexOf(MessageKindsIds.Defeated);
            if (kind >= 0)
            {
                MessagePost post = MessagePost.Empty;
                post.Tribe = Tribe(e.A);
                _ruleQueue.Post(kind, post);
            }
        }

        // The advisor hints (once each): own shaman dead → text 593, the local tribe killed a shaman → text 588 "Well Done! You
        // have killed the Enemy Shaman…"; not for an ally's (killed by our own fire or plague), which the original
        // congratulates on too.
        private void OnShamanDied(in SimEvent e)
        {
            TribeId victim = Tribe(e.A);
            TribeId killer = Tribe(e.B);
            int raw = _ruleLocal.Raw;
            if (victim == _ruleLocal && !_ownShamanHinted[raw])
            {
                _ownShamanHinted[raw] = PostHint(OwnShamanDiedText);
            }
            else if (killer == _ruleLocal && victim != _ruleLocal && !_world.Relations.IsAllied(_ruleLocal, victim) && !_shamanKillHinted[raw])
            {
                _shamanKillHinted[raw] = PostHint(ShamanKilledText);
            }
        }

        private bool PostHint(int textId)
        {
            int kind = _ruleQueue.Kinds.IndexOf(MessageKindsIds.Information);
            if (kind < 0)
            {
                return false;
            }

            MessagePost post = MessagePost.Empty;
            post.TextId = textId;
            _ruleQueue.Post(kind, post);
            return true;
        }

        /// <summary>Milestones of the victory gargoyle's worship announced to everyone (plan F19.6 §9.4), in %.</summary>
        public static readonly int[] GargoyleMilestonePercents = { 50, 75, 90 };

        private static readonly TextKey GargoyleProgressText = TextKey.Ui("ui.message.gargoyleProgress");

        // The victory gargoyle (plan F19.6 §9.4): a tribe whose worship there passes 50 / 75 / 90 % (the bar a human sees) is
        // announced to everyone, once per milestone; falling back below one lets it be announced again. A loaded match
        // announces the milestones already passed once.
        private void GargoyleMilestones()
        {
            if (_gargoyleTrigger == -2)
            {
                _gargoyleTrigger = WorshipSites.FindWinMatch(_world);
            }

            if (_gargoyleTrigger < 0)
            {
                return;
            }

            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                int percent = WorshipSites.PercentOf(_world, _gargoyleTrigger, TribeId.FromRaw(raw));
                int step = 0;
                while (step < GargoyleMilestonePercents.Length && percent >= GargoyleMilestonePercents[step])
                {
                    step++;
                }

                if (step > _gargoyleStep[raw])
                {
                    PostGargoyle(TribeId.FromRaw(raw), GargoyleMilestonePercents[step - 1]);
                }

                _gargoyleStep[raw] = step;
            }
        }

        private void PostGargoyle(TribeId tribe, int percent)
        {
            int kind = _single.Kinds.IndexOf(MessageKindsIds.Information);
            if (kind < 0 || _text == null)
            {
                return;
            }

            MessagePost post = MessagePost.Empty;
            post.Text = string.Format(System.Globalization.CultureInfo.InvariantCulture, _text.Get(GargoyleProgressText), tribe.Raw, percent);
            post.Tribe = tribe;
            EntityId site = _world.SiteBindings != null ? _world.SiteBindings.SiteOf(_gargoyleTrigger) : EntityId.None;
            if (TryPosition(site, out WorldCoord at, out _))
            {
                post.Location = at;
                SetCamera(ref post);
            }

            if (!PerTribe)
            {
                _single.Post(kind, post);
                return;
            }

            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                if (TribeId.FromRaw(raw) == _local || _world.Tribes[TribeId.FromRaw(raw)].InPlay)
                {
                    QueueOf(TribeId.FromRaw(raw)).Post(kind, post);
                }
            }
        }

        /// <summary>Original text of the own-shaman-dead hint.</summary>
        public const int OwnShamanDiedText = 593;

        /// <summary>Original text of the shaman-killed hint.</summary>
        public const int ShamanKilledText = 588;

        private bool TryPosition(EntityId id, out WorldCoord at, out TribeId tribe)
        {
            at = default;
            tribe = TribeId.Neutral;
            if (id.IsNone || _world == null)
            {
                return false;
            }

            IEntityView entities = _world.Entities;
            if (entities.Units.TryRead(id, out int slot))
            {
                ref readonly UnitData u = ref entities.Units.Read(slot);
                at = u.Transform.Position;
                tribe = u.Owner;
                return true;
            }

            if (entities.Buildings.TryRead(id, out slot))
            {
                ref readonly BuildingData b = ref entities.Buildings.Read(slot);
                at = b.Transform.Position;
                tribe = b.Owner;
                return true;
            }

            if (entities.Scenery.TryRead(id, out slot))
            {
                at = entities.Scenery.Read(slot).Transform.Position;
                return true;
            }

            return false;
        }

        private static TribeId Tribe(long raw) => raw >= 0 && raw <= TribeId.MaxTribes ? TribeId.FromRaw((int)raw) : TribeId.Neutral;

        // The point the camera looks at: the original moves the view position 0x800 along the heading to it; our camera's focus
        // is it.
        private WorldCoord CameraPoint()
        {
            return _camera != null ? _camera.Focus : default;
        }

        private int CameraAngle() => _camera != null ? _camera.Heading & 2047 : 0;

        // a message given a place also keeps the camera now as its way back.
        private void SetCamera(ref MessagePost post)
        {
            if (_camera != null)
            {
                post.Camera = CameraPoint();
                post.CameraAngle = CameraAngle();
            }
        }

        private void MoveCamera(WorldCoord at, int angle)
        {
            if (_camera == null)
            {
                return;
            }

            _panTarget = at;

            // From the World View the globe turns and goes down there instead.
            _camera.GoTo(at, angle >= 0 ? angle & 2047 : -1);
        }

        private Vector2 ToVirtual(Vector2 screen)
        {
            float scale = Mathf.Max(0.01f, _stack.ScaleOrOne);
            return new Vector2(screen.x / scale, (Screen.height - screen.y) / scale);
        }

        private Rect IconRect(int serial)
        {
            float scale = Mathf.Max(0.01f, _stack.ScaleOrOne);
            float height = Screen.height / scale;
            for (int i = 0; i < _stack.Stack.Count; i++)
            {
                if (_stack.Stack[i].Serial == serial)
                {
                    MessageStack.Icon icon = _stack.Stack[i];
                    return new Rect(_stack.Left, height - icon.Bottom - icon.Height, MessageStack.Width, icon.Height);
                }
            }

            return new Rect(_stack.Left, height - 24f, MessageStack.Width, 24f);
        }

        private Rect ViewRect()
        {
            float scale = Mathf.Max(0.01f, _stack.ScaleOrOne);
            float left = _stack.Left;
            return new Rect(left, 0f, (Screen.width / scale) - left, Screen.height / scale);
        }
    }
}
