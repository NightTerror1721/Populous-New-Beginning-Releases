using System;
using Populous.Core.Spatial;
using Populous.Data.Audio;
using Populous.Input.Controls;
using Populous.Input.Players;
using Populous.Simulation.Buildings;
using Populous.Simulation.Definitions;
using UnityEngine;

namespace Populous.Input.Buildings
{
    /// <summary>
    /// The player's side of build mode (plan F9.6, D17 / D18; opened from the panel, key map K5 dropped the provisional B
    /// key and its number keys): its keys (Space or R turns, Esc leaves) and, each frame in the mode, the plan under the pointer: placed on a click,
    /// cancelled or left on a right click, previewed with the reason of each cell and the first failure's text by the
    /// pointer. The views draw the preview from <see cref="Showing"/>, <see cref="Anchor"/> and <see cref="Reasons"/>.
    /// No allocation per frame except a new hint text when the shown reason changes.
    /// </summary>
    public sealed class BuildModeInput
    {
        private readonly ControlsHost _controls;
        private readonly IPointerTargets _targets;
        private readonly Action<UiSound> _sounds;
        private readonly PlacementReason[] _reasons;
        private int _shownKey = -1;

        /// <summary>Drives <paramref name="mode"/> from <paramref name="controls"/>, on the ground of <paramref name="targets"/>.</summary>
        /// <param name="maxCells">The most footprint cells a preview shows.</param>
        /// <param name="sounds">Plays the interface sounds (placed, refused, turned); may be null.</param>
        /// <exception cref="ArgumentNullException"><paramref name="mode"/>, <paramref name="controls"/> or <paramref name="targets"/> is null.</exception>
        public BuildModeInput(BuildModeController mode, ControlsHost controls, IPointerTargets targets, int maxCells, Action<UiSound> sounds)
        {
            Mode = mode ?? throw new ArgumentNullException(nameof(mode));
            _controls = controls ?? throw new ArgumentNullException(nameof(controls));
            _targets = targets ?? throw new ArgumentNullException(nameof(targets));
            _reasons = new PlacementReason[Math.Max(1, maxCells)];
            _sounds = sounds;
        }

        /// <summary>The build mode it drives.</summary>
        public BuildModeController Mode { get; }

        /// <summary>True when a preview was made this frame.</summary>
        public bool Showing { get; private set; }

        /// <summary>The previewed plan's anchor cell.</summary>
        public CellCoord Anchor { get; private set; }

        /// <summary>The previewed cells (at most the preview's capacity).</summary>
        public int Count { get; private set; }

        /// <summary>
        /// True when the whole plan fails: a reason about the plan rather than a cell (too many plans, not available, too
        /// far from own buildings, door blocked), so every cell shows red.
        /// </summary>
        public bool AllFailing { get; private set; }

        /// <summary>Each previewed cell's reason.</summary>
        public ReadOnlySpan<PlacementReason> Reasons => new ReadOnlySpan<PlacementReason>(_reasons, 0, Count);

        /// <summary>The plan and the first reason it fails, shown by the pointer; null: nothing to show.</summary>
        public string Text { get; private set; }

        /// <summary>Where the pointer was for <see cref="Text"/> (screen pixels, origin bottom-left).</summary>
        public Vector2 Pointer { get; private set; }

        /// <summary>True when a guard post would be placed where the pointer is (its marker follows the pointer).</summary>
        public bool PlacingPost => Showing && Mode.IsActive && Mode.State.IsGuardPost && !AllFailing && _reasons[0] == PlacementReason.Ok;

        /// <summary>Hides the preview and its text (another mode has the pointer).</summary>
        public void Hide()
        {
            Showing = false;
            Text = null;
        }

        /// <summary>Reads build mode's keys; true when a key was build mode's (nothing else may take it this frame).</summary>
        public bool ReadKeys()
        {
            PopulousControls.GameActions game = _controls.Controls.Game;
            if (!Mode.IsActive)
            {
                return false;
            }

            if (game.Cancel.WasPressedThisFrame())
            {
                Mode.Close();
                return true;
            }

            if (game.TurnPlan.WasPressedThisFrame())
            {
                if (!Mode.State.IsGuardPost)
                {
                    _sounds?.Invoke(UiSound.BuildingRotated);
                }

                Mode.Turn(1);
                return true;
            }

            return false;
        }

        /// <summary>
        /// One frame in build mode with the pointer at <paramref name="position"/>: a click places, a right click cancels an
        /// own plan there or leaves; then the preview.
        /// </summary>
        /// <param name="overPanel">The pointer is over the HUD or a panel: no plan.</param>
        /// <param name="hasFrame">The camera's frame of this frame is known (the ground can be previewed).</param>
        /// <param name="drawsPreview">A view draws the preview (else only clicks count).</param>
        public void Update(Vector2 position, bool overPanel, bool primaryPressed, bool secondaryPressed, bool hasFrame, bool drawsPreview)
        {
            Showing = false;
            if (overPanel || !_targets.TryGround(position, out WorldCoord ground) || !hasFrame)
            {
                Text = null;
                return;
            }

            if (primaryPressed)
            {
                bool sent = Mode.Place(ground, (_controls.Modifiers & ModifierKeys.Ctrl) != 0);
                if (!Mode.RemovedPost) // removing a guard post marker plays nothing
                {
                    _sounds?.Invoke(sent ? UiSound.BuildingPlaced : UiSound.PlacementRefused);
                }
            }
            else if (secondaryPressed)
            {
                Mode.CancelOrLeave(ground);
            }

            if (!Mode.IsActive || !drawsPreview)
            {
                Text = null;
                return;
            }

            ReadOnlySpan<FootprintCell> cells = Mode.Cells();
            int count = Math.Min(cells.Length, _reasons.Length);
            var reasons = new Span<PlacementReason>(_reasons, 0, count);
            reasons.Clear();
            PlacementResult result = Mode.Preview(ground, reasons, out CellCoord anchor);
            Showing = true;
            Anchor = anchor;
            Count = count;
            AllFailing = FailsAsAWhole(result, reasons);
            Pointer = position;
            int shown = (Mode.State.Key << 8) | (int)result.Reason;
            if (shown != _shownKey || Text == null)
            {
                _shownKey = shown;
                string name = Mode.PlanName;
                Text = result.Ok ? name : name + ": " + ReasonText(result.Reason);
            }
        }

        /// <summary>
        /// Whether a failing <paramref name="result"/> must paint every cell red: no cell of <paramref name="cellReasons"/>
        /// carries the failure (the reason is about the whole plan, or the failing cell lies past the preview's capacity).
        /// </summary>
        public static bool FailsAsAWhole(PlacementResult result, ReadOnlySpan<PlacementReason> cellReasons)
        {
            if (result.Ok)
            {
                return false;
            }

            if (result.Reason == PlacementReason.TooManyPlans || result.Reason == PlacementReason.NotAvailable)
            {
                return true; // checked before the cells: the cells may still list their own reasons
            }

            for (int i = 0; i < cellReasons.Length; i++)
            {
                if (cellReasons[i] != PlacementReason.Ok)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>The words of a placement refusal by the pointer.</summary>
        public static string ReasonText(PlacementReason reason)
        {
            switch (reason)
            {
                case PlacementReason.TooManyPlans: return "too many plans";
                case PlacementReason.BlockedByScenery: return "something is in the way";
                case PlacementReason.Unexplored: return "not explored";
                case PlacementReason.Occupied: return "another building is there";
                case PlacementReason.TooSteep: return "too steep";
                case PlacementReason.NotLand: return "needs land";
                case PlacementReason.NeedsCoast: return "needs the coast";
                case PlacementReason.MarginBlocked: return "too close to a building";
                case PlacementReason.TooFarFromOwn: return "too far from your buildings";
                case PlacementReason.EntranceBlocked: return "the door is blocked";
                case PlacementReason.NotAvailable: return "not available";
                case PlacementReason.DestroyedLand: return "destroyed land";
                case PlacementReason.OnReincarnationSite: return "reincarnation site";
                default: return reason.ToString();
            }
        }
    }
}
