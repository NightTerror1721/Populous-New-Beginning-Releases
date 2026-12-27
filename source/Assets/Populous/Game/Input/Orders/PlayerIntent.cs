using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Simulation.Selection;

namespace Populous.Input.Orders
{
    /// <summary>What a gesture or a key means, before it becomes a command (plan F6.5).</summary>
    public readonly struct PlayerIntent
    {
        private PlayerIntent(IntentKind kind, SelectionMode mode, EntityId unit, WorldCoord point, WorldOffset diagonal, Angle heading,
            int group, bool flipKeepSelection = false, bool queue = false, bool force = false)
        {
            FlipKeepSelection = flipKeepSelection;
            Queue = queue;
            Force = force;
            Kind = kind;
            Mode = mode;
            Unit = unit;
            Point = point;
            Diagonal = diagonal;
            Heading = heading;
            Group = group;
        }

        /// <summary>Nothing to do.</summary>
        public static PlayerIntent None => default;

        /// <summary>What was asked.</summary>
        public IntentKind Kind { get; }

        /// <summary>How a selection combines with the current one.</summary>
        public SelectionMode Mode { get; }

        /// <summary>The follower (select one, same type).</summary>
        public EntityId Unit { get; }

        /// <summary>The destination of an order, or the box's start corner.</summary>
        public WorldCoord Point { get; }

        /// <summary>The box's diagonal (shortest wrapped offset from <see cref="Point"/>).</summary>
        public WorldOffset Diagonal { get; }

        /// <summary>The camera heading the box is aligned with.</summary>
        public Angle Heading { get; }

        /// <summary>The command group (F6.6).</summary>
        public int Group { get; }

        /// <summary>An order with Alt held: <i>Stay Selected</i> is flipped for this order only (answer 4).</summary>
        public bool FlipKeepSelection { get; }

        /// <summary>An order with Ctrl held: queued after the units' current orders (plan F8, D8).</summary>
        public bool Queue { get; }

        /// <summary>An order with Shift held: forced (stored now; its meaning comes in F11, plan F8, D8).</summary>
        public bool Force { get; }

        /// <summary>Selects one follower.</summary>
        public static PlayerIntent SelectUnit(EntityId unit, SelectionMode mode) =>
            new PlayerIntent(IntentKind.SelectUnit, mode, unit, default, default, default, 0);

        /// <summary>Selects the visible own followers of <paramref name="unit"/>'s type.</summary>
        public static PlayerIntent SelectSameType(EntityId unit, SelectionMode mode) =>
            new PlayerIntent(IntentKind.SelectSameType, mode, unit, default, default, default, 0);

        /// <summary>Selects the followers in a box.</summary>
        public static PlayerIntent SelectArea(WorldCoord corner, WorldOffset diagonal, Angle heading, SelectionMode mode) =>
            new PlayerIntent(IntentKind.SelectArea, mode, default, corner, diagonal, heading, 0);

        /// <summary>Deselects everything.</summary>
        public static PlayerIntent ClearSelection() =>
            new PlayerIntent(IntentKind.ClearSelection, default, default, default, default, default, 0);

        /// <summary>
        /// The selection walks to <paramref name="destination"/> (Alt held: <paramref name="flipKeepSelection"/>; Ctrl:
        /// <paramref name="queue"/>; Shift: <paramref name="force"/>).
        /// </summary>
        public static PlayerIntent Move(WorldCoord destination, bool flipKeepSelection = false, bool queue = false, bool force = false) =>
            new PlayerIntent(IntentKind.Move, default, default, destination, default, default, 0, flipKeepSelection, queue, force);

        /// <summary>The selection builds <paramref name="building"/> (its door at <paramref name="point"/>).</summary>
        public static PlayerIntent Build(EntityId building, WorldCoord point, bool flipKeepSelection = false, bool queue = false, bool force = false) =>
            new PlayerIntent(IntentKind.Build, default, building, point, default, default, 0, flipKeepSelection, queue, force);

        /// <summary>The selection goes into <paramref name="building"/> (plan F9.9).</summary>
        public static PlayerIntent Enter(EntityId building, WorldCoord point, bool flipKeepSelection = false, bool queue = false, bool force = false) =>
            new PlayerIntent(IntentKind.Enter, default, building, point, default, default, 0, flipKeepSelection, queue, force);

        /// <summary>The selection gets on <paramref name="vehicle"/> (plan F12.1.3).</summary>
        public static PlayerIntent Board(EntityId vehicle, WorldCoord point, bool flipKeepSelection = false, bool queue = false, bool force = false) =>
            new PlayerIntent(IntentKind.Board, default, vehicle, point, default, default, 0, flipKeepSelection, queue, force);

        /// <summary>Everyone aboard <paramref name="vehicle"/> gets off.</summary>
        public static PlayerIntent LeaveVehicle(EntityId vehicle) =>
            new PlayerIntent(IntentKind.LeaveVehicle, default, vehicle, default, default, default, 0);

        /// <summary>The selection attacks <paramref name="target"/>, an enemy person or building (plan F11.5).</summary>
        public static PlayerIntent Attack(EntityId target, WorldCoord point, bool flipKeepSelection = false, bool queue = false, bool force = false) =>
            new PlayerIntent(IntentKind.Attack, default, target, point, default, default, 0, flipKeepSelection, queue, force);

        /// <summary>The selection worships at <paramref name="site"/> (plan F10.7).</summary>
        public static PlayerIntent Worship(EntityId site, WorldCoord point, bool flipKeepSelection = false, bool queue = false, bool force = false) =>
            new PlayerIntent(IntentKind.Worship, default, site, point, default, default, 0, flipKeepSelection, queue, force);

        /// <summary>The selection guards the guard post whose cell centre is <paramref name="point"/>.</summary>
        public static PlayerIntent Guard(WorldCoord point, bool flipKeepSelection = false, bool queue = false, bool force = false) =>
            new PlayerIntent(IntentKind.Guard, default, default, point, default, default, 0, flipKeepSelection, queue, force);

        /// <summary>Selects the guards and patrollers of the guard post at <paramref name="point"/> (its cell centre).</summary>
        public static PlayerIntent SelectGuards(WorldCoord point) =>
            new PlayerIntent(IntentKind.SelectGuards, SelectionMode.Add, default, point, default, default, 0);

        /// <summary>The selection gathers wood at <paramref name="source"/> (a tree or pile) standing at <paramref name="point"/>.</summary>
        public static PlayerIntent GatherWood(EntityId source, WorldCoord point, bool flipKeepSelection = false, bool queue = false, bool force = false) =>
            new PlayerIntent(IntentKind.GatherWood, default, source, point, default, default, 0, flipKeepSelection, queue, force);

        /// <summary>Makes command group <paramref name="group"/> exactly the selection (Shift + key).</summary>
        public static PlayerIntent AssignGroup(int group) =>
            new PlayerIntent(IntentKind.AssignGroup, default, default, default, default, default, group);

        /// <summary>Selects the members of <paramref name="group"/> (key: Replace; Ctrl + key: Add).</summary>
        public static PlayerIntent SelectGroup(int group, SelectionMode mode) =>
            new PlayerIntent(IntentKind.SelectGroup, mode, default, default, default, default, group);

        /// <summary>The camera goes to <paramref name="group"/> and selects it (Alt + key).</summary>
        public static PlayerIntent FocusGroup(int group) =>
            new PlayerIntent(IntentKind.FocusGroup, SelectionMode.Replace, default, default, default, default, group);

        /// <summary>Restores the previous selection (Shift + Backspace, D23).</summary>
        public static PlayerIntent PreviousSelection() =>
            new PlayerIntent(IntentKind.PreviousSelection, SelectionMode.Replace, default, default, default, default, 0);

        /// <summary>"Kind …" (allocates; debug only).</summary>
        public override string ToString() => Kind + " " + Mode + " " + Unit + " " + Point + (Group != 0 ? " g" + Group : "");
    }
}
