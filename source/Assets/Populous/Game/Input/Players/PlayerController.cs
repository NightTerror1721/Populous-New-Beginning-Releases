using System;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Input.Controls;
using Populous.Input.Orders;
using Populous.Input.Pointer;
using Populous.Simulation.Commands.Orders;
using Populous.Simulation.Selection;

namespace Populous.Input.Players
{
    /// <summary>
    /// The local player's pointer, once per frame after the views are placed (plan F6.5): the two buttons' gestures →
    /// what is under the pointer → <see cref="OrderResolver"/> → <see cref="CommandIssuer"/>. While the primary button
    /// drags, <see cref="Box"/> is the box the simulation will evaluate, for the scene to draw. A press over the interface
    /// is not a gesture; pressing the other button cancels a press in progress (as does <see cref="Cancel"/>, when the
    /// console takes the keyboard). The group keys (<see cref="OnGroupKey"/>, F6.6) and Shift + Backspace
    /// (<see cref="OnPreviousSelection"/>, D23) come from the scene's key map. No allocation per frame.
    /// </summary>
    public sealed class PlayerController
    {
        private readonly CommandIssuer _issuer;
        private readonly PlayerSettings _settings;
        private readonly ISelectionView _selection;
        private readonly IPointerTargets _targets;
        private readonly MapMetrics _metrics;
        private readonly PointerGesture _primary;
        private readonly PointerGesture _secondary;
        private readonly EntityId[] _sameType = new EntityId[OrderLimits.MaxListedUnits];
        private readonly IGroupCamera _camera;
        private readonly GroupKeyTaps _taps = new GroupKeyTaps();
        private bool _primaryIgnored;
        private bool _secondaryIgnored;
        private bool _primaryWasHeld;
        private bool _secondaryWasHeld;
        private PointerTarget _primaryTarget;
        private PointerTarget _secondaryTarget;
        private bool _selectionPending;
        private int _pendingVersion;
        private double _pendingSince;
        private double _now;

        /// <summary>
        /// How long a selection command that changed nothing (an empty box, a click over an empty selection) still
        /// counts as a pending selection: past it, the command has surely been applied, so the old selection stands.
        /// </summary>
        public const double PendingSeconds = 0.5;

        public PlayerController(CommandIssuer issuer, PlayerSettings settings, ISelectionView selection, IPointerTargets targets,
            MapMetrics metrics, IGroupCamera camera = null)
        {
            _camera = camera;
            _issuer = issuer ?? throw new ArgumentNullException(nameof(issuer));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _selection = selection ?? throw new ArgumentNullException(nameof(selection));
            _targets = targets ?? throw new ArgumentNullException(nameof(targets));
            _metrics = metrics;
            _primary = new PointerGesture(metrics, 0, settings.DoubleClickSeconds);
            _secondary = new PointerGesture(metrics, 1, settings.DoubleClickSeconds) { CanDrag = false };
        }

        /// <summary>The local tribe's last selections (D23), observed every <see cref="Update"/>.</summary>
        public SelectionHistory History { get; } = new SelectionHistory();

        /// <summary>True while the primary button drags a box.</summary>
        public bool HasBox { get; private set; }

        /// <summary>The box being dragged (valid while <see cref="HasBox"/>): built as the simulation will build it.</summary>
        public GroundBox Box { get; private set; }

        /// <summary>Counts the primary-button clicks (the views compare it to see a new one).</summary>
        public int ClickCount { get; private set; }

        /// <summary>What the last primary click was on (a person, the ground or nothing).</summary>
        public PointerTarget LastClick { get; private set; }

        /// <summary>What the last primary click asked for (<see cref="IntentKind.None"/> when nothing).</summary>
        public IntentKind LastClickIntent { get; private set; }

        /// <summary>The last intent sent (tests and the debug panel).</summary>
        public PlayerIntent LastIntent { get; private set; }

        /// <summary>Feeds one frame; <paramref name="cameraHeading"/> aligns the box with the view (see <c>SelectionHeading</c>).</summary>
        public void Update(in PointerFrame frame, Angle cameraHeading)
        {
            _now = frame.Time;
            _primary.DoubleClickSeconds = _settings.DoubleClickSeconds;
            _secondary.DoubleClickSeconds = _settings.DoubleClickSeconds;
            History.Observe(_selection, _issuer.Player.Tribe);
            bool hasGround = _targets.TryGround(frame.Screen, out WorldCoord ground);

            // A press that starts over the interface belongs to the interface until it is released.
            bool primaryHeld = Accept(frame.PrimaryHeld, frame.OverInterface, _primary, ref _primaryIgnored);
            bool secondaryHeld = Accept(frame.SecondaryHeld, frame.OverInterface, _secondary, ref _secondaryIgnored);

            // The other button abandons a press in progress (a right-click drops the box being dragged), whichever was first;
            // that second press only cancels: it is tracked and dropped at once, so its release reports nothing.
            bool primaryStarts = primaryHeld && !_primaryWasHeld;
            bool secondaryStarts = secondaryHeld && !_secondaryWasHeld;
            _primaryWasHeld = primaryHeld;
            _secondaryWasHeld = secondaryHeld;
            if (secondaryStarts && _primary.IsPressed)
            {
                CancelWith(_primary, _secondary, hasGround, ground, frame);
                HasBox = false;
                secondaryStarts = false;
            }
            else if (primaryStarts && _secondary.IsPressed)
            {
                CancelWith(_secondary, _primary, hasGround, ground, frame);
                primaryStarts = false;
            }

            GestureEvent primary = _primary.Update(primaryHeld, hasGround, ground, frame.Screen, frame.Modifiers, frame.Time);
            GestureEvent secondary = _secondary.Update(secondaryHeld, hasGround, ground, frame.Screen, frame.Modifiers, frame.Time);

            // A click acts on what was under the pointer when it was pressed (answer 1): a walking follower or a moving camera
            // must not turn a slow click into a click on the ground.
            if (primaryStarts && _primary.IsPressed)
            {
                _primaryTarget = _targets.TargetAt(frame.Screen);
            }

            if (secondaryStarts && _secondary.IsPressed)
            {
                _secondaryTarget = _targets.TargetAt(frame.Screen);
            }

            IntentKind primaryIntent = Handle(primary, _primaryTarget, cameraHeading);
            Handle(secondary, _secondaryTarget, cameraHeading);
            if (primary.IsClick)
            {
                // The views' cues of a click (the sparkle on the ground, the brackets' flash), whether or not it ordered.
                ClickCount++;
                LastClick = _primaryTarget;
                LastClickIntent = primaryIntent;
            }
        }

        /// <summary>
        /// A press of group key <paramref name="group"/> (1 … the match's groups) with <paramref name="modifiers"/> held at
        /// <paramref name="time"/>: Shift makes the group, the key selects it, Ctrl adds it, Alt brings the camera to it and
        /// selects it. The same key tapped twice centres the camera on the group (D18): the first tap already selected it, so
        /// the second sends nothing.
        /// </summary>
        public void OnGroupKey(int group, ModifierKeys modifiers, double time)
        {
            _now = time;
            if (!_selection.Rules.IsGroup(group))
            {
                return;
            }

            _taps.Seconds = _settings.DoubleTapSeconds;
            if (_taps.Press(group, modifiers, time))
            {
                _camera?.FocusOnGroup(group);
                return;
            }

            PlayerIntent intent = OrderResolver.ResolveGroupKey(group, modifiers);
            if (intent.Kind == IntentKind.FocusGroup)
            {
                _camera?.FocusOnGroup(group);
            }

            LastIntent = intent;
            NoteSelection(intent.Kind);
            _issuer.Issue(intent);
        }

        /// <summary>Shift + Backspace (D23): the previous selection of the local tribe, if the history has one.</summary>
        public void OnPreviousSelection()
        {
            TribeId tribe = _issuer.Player.Tribe;
            History.Observe(_selection, tribe);
            if (!History.TryRestore(_selection, tribe, out EntityId[] ids, out int count))
            {
                return;
            }

            LastIntent = PlayerIntent.PreviousSelection();
            NoteSelection(IntentKind.PreviousSelection);
            _issuer.IssueListed(SelectionMode.Replace, ids, count);
        }

        /// <summary>
        /// Drops any press in progress (the console opened, the window lost focus, cast or build mode has the pointer). A
        /// button still held belongs to whoever took it until it is released: it starts no gesture here afterwards, so the
        /// press that cast a spell (and left cast mode) does not also select or order on its release. As the original, where
        /// one mouse event maps to one action through the current input mode's bindings.
        /// </summary>
        public void Cancel()
        {
            _primaryIgnored = true; // reset by Accept as soon as the button is up
            _secondaryIgnored = true;
            _primary.Cancel();
            _secondary.Cancel();
            _taps.Reset();
            HasBox = false;
        }

        /// <summary>Cancels <paramref name="pressed"/>; <paramref name="other"/>'s new press is tracked and dropped at once.</summary>
        private static void CancelWith(PointerGesture pressed, PointerGesture other, bool hasGround, WorldCoord ground,
            in PointerFrame frame)
        {
            pressed.Cancel();
            other.Update(true, hasGround, ground, frame.Screen, frame.Modifiers, frame.Time);
            other.Cancel();
        }

        private static bool Accept(bool held, bool overInterface, PointerGesture gesture, ref bool ignored)
        {
            if (!held)
            {
                ignored = false;
                return false;
            }

            if (!gesture.IsPressed && (ignored || overInterface))
            {
                ignored = true;
                return false;
            }

            return true;
        }

        private IntentKind Handle(in GestureEvent gesture, in PointerTarget pressTarget, Angle heading)
        {
            switch (gesture.Kind)
            {
                case GestureKind.None:
                    return IntentKind.None;
                case GestureKind.DragStart:
                case GestureKind.DragUpdate:
                    HasBox = true;
                    Box = GroundBox.FromDrag(gesture.PressGround, _metrics.Offset(gesture.PressGround, gesture.CurrentGround), heading,
                        _selection.Rules.BoxMaxSideUnits, _metrics);
                    return IntentKind.None;
                case GestureKind.Cancel:
                    HasBox = false;
                    return IntentKind.None;
                case GestureKind.DragEnd:
                    HasBox = false;
                    break;
            }

            PointerTarget target = gesture.IsClick ? pressTarget : PointerTarget.Nothing;
            PlayerIntent intent = OrderResolver.Resolve(gesture, target, HasSelection(), heading, _metrics);
            if (intent.Kind == IntentKind.None)
            {
                return IntentKind.None;
            }

            LastIntent = intent;
            NoteSelection(intent.Kind);
            if (intent.Kind == IntentKind.SelectSameType)
            {
                int count = _targets.CollectSameType(intent.Unit, _sameType);
                if (count > 0)
                {
                    _issuer.IssueListed(intent.Mode, _sameType, count);
                    return intent.Kind;
                }

                // Nothing visible of his type (he left the screen between the clicks): select him alone.
                _issuer.Issue(PlayerIntent.SelectUnit(intent.Unit, intent.Mode));
                return intent.Kind;
            }

            _issuer.Issue(intent);
            return intent.Kind;
        }
    
        /// <summary>
        /// Whether the tribe has (or is about to have) a selection. A selection command waits for its tick, so right after
        /// one is sent (or while paused) the simulation still reports the old selection: until its version moves, a pending
        /// selection counts as one. If that command changed nothing, a move sent meanwhile is refused by the simulation
        /// (nothing to move) and costs nothing.
        /// </summary>
        private bool HasSelection()
        {
            TribeId tribe = _issuer.Player.Tribe;
            if (_selectionPending && (_selection.VersionOf(tribe) != _pendingVersion || _now - _pendingSince > PendingSeconds))
            {
                _selectionPending = false;
            }

            return _selectionPending || _selection.CountOf(tribe) > 0;
        }

        private void NoteSelection(IntentKind kind)
        {
            switch (kind)
            {
                case IntentKind.SelectUnit:
                case IntentKind.SelectArea:
                case IntentKind.SelectSameType:
                case IntentKind.SelectGroup:
                case IntentKind.PreviousSelection:
                case IntentKind.SelectGuards:
                    _selectionPending = true;
                    _pendingVersion = _selection.VersionOf(_issuer.Player.Tribe);
                    _pendingSince = _now;
                    return;
                case IntentKind.ClearSelection:
                    _selectionPending = false;
                    return;
            }
        }
    }
}
