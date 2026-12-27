using Populous.Core.Identity;
using Populous.Core.Spatial;

namespace Populous.Input.Orders
{
    /// <summary>What is under the pointer: the person the picker found, else the ground.</summary>
    public readonly struct PointerTarget
    {
        private PointerTarget(PointerTargetKind kind, EntityId unit, bool isSelected, WorldCoord ground, bool ownRiders = false)
        {
            OwnRiders = ownRiders;
            Kind = kind;
            Unit = unit;
            IsSelected = isSelected;
            Ground = ground;
        }

        /// <summary>Nothing under the pointer.</summary>
        public static PointerTarget Nothing => default;

        /// <summary>The kind.</summary>
        public PointerTargetKind Kind { get; }

        /// <summary>The person, for unit kinds; the tree or pile, for <see cref="PointerTargetKind.WoodSource"/>.</summary>
        public EntityId Unit { get; }

        /// <summary>True when the person is selected by the local tribe.</summary>
        public bool IsSelected { get; }

        /// <summary>True for a vehicle whose driver is of the local tribe.</summary>
        public bool OwnRiders { get; }

        /// <summary>The ground point (a person's: where he stands).</summary>
        public WorldCoord Ground { get; }

        /// <summary>The landscape at <paramref name="ground"/>.</summary>
        public static PointerTarget OnGround(WorldCoord ground) => new PointerTarget(PointerTargetKind.Ground, EntityId.None, false, ground);

        /// <summary>A tree or wood pile standing at <paramref name="position"/>.</summary>
        public static PointerTarget OnWoodSource(EntityId source, WorldCoord position) =>
            new PointerTarget(PointerTargetKind.WoodSource, source, false, position);

        /// <summary>An own plan or building under construction (<paramref name="position"/>: its door).</summary>
        public static PointerTarget OnBuildSite(EntityId building, WorldCoord position) =>
            new PointerTarget(PointerTargetKind.BuildSite, building, false, position);

        /// <summary>An own finished building with a room (<paramref name="position"/>: the ground under the pointer).</summary>
        public static PointerTarget OnEnterable(EntityId building, WorldCoord position) =>
            new PointerTarget(PointerTargetKind.Enterable, building, false, position);

        /// <summary>A worship site standing at <paramref name="position"/>.</summary>
        public static PointerTarget OnWorshipSite(EntityId site, WorldCoord position) =>
            new PointerTarget(PointerTargetKind.WorshipSite, site, false, position);

        /// <summary>The pointer is over an enemy building (plan F11.5).</summary>
        public static PointerTarget OnEnemyBuilding(EntityId building, WorldCoord position) =>
            new PointerTarget(PointerTargetKind.EnemyBuilding, building, false, position);

        /// <summary>The pointer is over an enemy person (plan F11.5).</summary>
        public static PointerTarget OnEnemyUnit(EntityId unit, WorldCoord position) =>
            new PointerTarget(PointerTargetKind.EnemyUnit, unit, false, position);

        /// <summary>A vehicle at <paramref name="position"/> (plan F12.1.3), with <paramref name="ownRiders"/> aboard or not.</summary>
        public static PointerTarget OnVehicle(EntityId vehicle, WorldCoord position, bool ownRiders = false) =>
            new PointerTarget(PointerTargetKind.Vehicle, vehicle, false, position, ownRiders);

        /// <summary>A guard post marker on the cell whose centre is <paramref name="centre"/>.</summary>
        public static PointerTarget OnGuardPost(WorldCoord centre) => new PointerTarget(PointerTargetKind.GuardPost, EntityId.None, false, centre);

        /// <summary>A person standing at <paramref name="position"/>.</summary>
        public static PointerTarget OnUnit(EntityId unit, bool own, bool isSelected, WorldCoord position) =>
            new PointerTarget(own ? PointerTargetKind.OwnUnit : PointerTargetKind.OtherUnit, unit, own && isSelected, position);
    }
}
