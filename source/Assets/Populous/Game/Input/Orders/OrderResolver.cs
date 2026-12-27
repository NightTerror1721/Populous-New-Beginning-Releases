using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Input.Controls;
using Populous.Input.Pointer;
using Populous.Simulation.Selection;

namespace Populous.Input.Orders
{
    /// <summary>
    /// What a gesture means: one table of rules, pure and stateless, so every rule has its test and later phases add rows
    /// instead of conditions spread over the scene.
    /// <list type="table">
    /// <item>Click primary on an own follower: select him, replacing the selection; nothing when he is already selected
    /// (the original's packet 0x7b, Q5). With Ctrl: add him, or deselect him when he is selected (D21).</item>
    /// <item>Double-click primary on an own follower: every visible own follower of his type (Ctrl adds, D22).</item>
    /// <item>Click primary on the ground with a selection: move there (Ctrl queues it, Shift forces it, plan F8 D8; Alt flips
    /// <i>Stay Selected</i> for this order, as the
    /// original); without one, nothing.</item>
    /// <item>Ctrl + Alt + click primary on the ground with a selection: the next patrol point, a chained guard order there
    /// (<see cref="PlacesPatrolPoint"/>).</item>
    /// <item>Click primary on a tree or wood pile with a selection: gather wood there (plan F8.5; Ctrl / Shift / Alt as for a
    /// move).</item>
    /// <item>Click primary on another tribe's person with a selection: move to where he stands (F11 makes it an attack).</item>
    /// <item>Click primary on a vehicle: with a selection, board it (Shift forces, Alt as for a move); without one, select its
    /// riders; Ctrl + click toggles its riders in the selection (plan F12.1.3). Shift + click on one with own people aboard:
    /// they
    /// all get off, whoever is selected (0.1.7).</item>
    /// <item>Drag end primary: the followers in the box (Ctrl adds).</item>
    /// <item>Click secondary with a selection: deselect everything, whatever is under the pointer (the query opens too);
    /// without
    /// one, on a thing only the query.</item>
    /// <item>Group key: Shift makes the group, Alt brings the camera to it and selects it, Ctrl adds it, alone it selects it
    /// (the double tap is the caller's, D18).</item>
    /// </list>
    /// </summary>
    public static class OrderResolver
    {
        /// <summary>
        /// The intent of a press of group key <paramref name="group"/> with <paramref name="modifiers"/> held. Shift wins
        /// over Alt, Alt over Ctrl.
        /// </summary>
        public static PlayerIntent ResolveGroupKey(int group, ModifierKeys modifiers)
        {
            if ((modifiers & ModifierKeys.Shift) != 0)
            {
                return PlayerIntent.AssignGroup(group);
            }

            if ((modifiers & ModifierKeys.Alt) != 0)
            {
                return PlayerIntent.FocusGroup(group);
            }

            return PlayerIntent.SelectGroup(group, (modifiers & ModifierKeys.Ctrl) != 0 ? SelectionMode.Add : SelectionMode.Replace);
        }

        /// <summary>
        /// Whether a click with <paramref name="modifiers"/> on a <paramref name="target"/> sets a patrol point (in the
        /// original: Ctrl and Alt held raise <c>ON_GUARD_POST</c> wherever the pointer is, wood, vehicles and buildings come
        /// first). A worship site keeps its own order [P]: no post fits on its cells, so the original only shows the "no" sign
        /// there.
        /// </summary>
        public static bool PlacesPatrolPoint(PointerTargetKind target, ModifierKeys modifiers) =>
            (modifiers & ModifierKeys.Ctrl) != 0 && (modifiers & ModifierKeys.Alt) != 0
            && (target == PointerTargetKind.Ground || target == PointerTargetKind.OtherUnit);

        /// <summary>The intent of <paramref name="gesture"/> over <paramref name="target"/>.</summary>
        public static PlayerIntent Resolve(in GestureEvent gesture, in PointerTarget target, bool hasSelection, Angle cameraHeading,
            in MapMetrics metrics)
        {
            bool ctrl = (gesture.Modifiers & ModifierKeys.Ctrl) != 0;
            bool alt = (gesture.Modifiers & ModifierKeys.Alt) != 0;
            bool shift = (gesture.Modifiers & ModifierKeys.Shift) != 0;
            if (gesture.Button == 1)
            {
                // The original default binding 163: with followers selected (pointer modes 0xc / 0x10) a right release, any
                // modifier, is action 0x83 → packet 0x1e (in the original: deselect) whatever is under the pointer; the query
                // (action 0x72) is the press's and comes on top. Without a selection only the ground clears (a no-op).
                return gesture.IsClick && (hasSelection || target.Kind == PointerTargetKind.Ground || target.Kind == PointerTargetKind.Nothing)
                    ? PlayerIntent.ClearSelection()
                    : PlayerIntent.None;
            }

            if (gesture.Button != 0)
            {
                return PlayerIntent.None;
            }

            if (gesture.Kind == GestureKind.DragEnd)
            {
                return gesture.HasPressGround
                    ? PlayerIntent.SelectArea(gesture.PressGround, metrics.Offset(gesture.PressGround, gesture.CurrentGround), cameraHeading,
                        ctrl ? SelectionMode.Add : SelectionMode.Replace)
                    : PlayerIntent.None;
            }

            if (!gesture.IsClick)
            {
                return PlayerIntent.None;
            }

            if (hasSelection && PlacesPatrolPoint(target.Kind, gesture.Modifiers))
            {
                return PlayerIntent.Guard(target.Ground, false, true, shift);
            }

            switch (target.Kind)
            {
                case PointerTargetKind.OwnUnit:
                    if (gesture.Kind == GestureKind.DoubleClick)
                    {
                        return PlayerIntent.SelectSameType(target.Unit, ctrl ? SelectionMode.Add : SelectionMode.Replace);
                    }

                    if (ctrl)
                    {
                        return PlayerIntent.SelectUnit(target.Unit, target.IsSelected ? SelectionMode.Toggle : SelectionMode.Add);
                    }

                    return target.IsSelected ? PlayerIntent.None : PlayerIntent.SelectUnit(target.Unit, SelectionMode.Replace);

                case PointerTargetKind.BuildSite:
                    return hasSelection ? PlayerIntent.Build(target.Unit, target.Ground, alt, ctrl, shift) : PlayerIntent.None;

                case PointerTargetKind.Enterable:
                    return hasSelection ? PlayerIntent.Enter(target.Unit, target.Ground, alt, ctrl, shift) : PlayerIntent.None;

                case PointerTargetKind.Vehicle:
                    if (shift && !ctrl && target.OwnRiders)
                    {
                        return PlayerIntent.LeaveVehicle(target.Unit);
                    }

                    if (hasSelection && !ctrl)
                    {
                        return PlayerIntent.Board(target.Unit, target.Ground, alt, false, shift);
                    }

                    return PlayerIntent.SelectUnit(target.Unit, ctrl ? SelectionMode.Toggle : SelectionMode.Replace);

                case PointerTargetKind.WoodSource:
                    return hasSelection ? PlayerIntent.GatherWood(target.Unit, target.Ground, alt, ctrl, shift) : PlayerIntent.None;

                case PointerTargetKind.WorshipSite:
                    return hasSelection ? PlayerIntent.Worship(target.Unit, target.Ground, alt, ctrl, shift) : PlayerIntent.None;

                case PointerTargetKind.GuardPost:
                    // With nobody selected the post is selectable: its users, as its popup's slot (0x66).
                    return hasSelection ? PlayerIntent.Guard(target.Ground, alt, ctrl, shift) : PlayerIntent.SelectGuards(target.Ground);

                case PointerTargetKind.EnemyUnit:
                case PointerTargetKind.EnemyBuilding:
                    return hasSelection ? PlayerIntent.Attack(target.Unit, target.Ground, alt, ctrl, shift) : PlayerIntent.None;

                case PointerTargetKind.Ground:
                case PointerTargetKind.OtherUnit:
                    return hasSelection ? PlayerIntent.Move(target.Ground, alt, ctrl, shift) : PlayerIntent.None;

                default:
                    return PlayerIntent.None;
            }
        }
    }
}
