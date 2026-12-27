namespace Populous.Simulation.Orders
{
    /// <summary>
    /// Order kinds, for events and feedback (plan F6.5). An open set: later phases add values (F8 gather and build, F11
    /// attack…); the numbers are stable because replays and scripts see them.
    /// </summary>
    public enum OrderKind : ushort
    {
        /// <summary>No order.</summary>
        None = 0,

        /// <summary>Walk to a point (<c>order.move</c>).</summary>
        Move = 1,

        /// <summary>Chop wood at a tree or take it from a pile (<c>order.gather-wood</c>, plan F8.5).</summary>
        GatherWood = 2,

        /// <summary>Drop the carried wood where the unit stands (<c>order.drop-wood</c>, plan F8.5).</summary>
        DropWood = 3,

        /// <summary>Build or repair a plan or building (<c>order.build</c>, plan F9.7).</summary>
        Build = 4,

        /// <summary>Go into an own building with room (plan F9.9; the original's GO_IN): the target is the building.</summary>
        EnterBuilding = 5,

        /// <summary>
        /// Take an own building in dismantle mode apart (braves only): the target is the building. Build and go-in orders on
        /// such a building become this.
        /// </summary>
        Dismantle = 6,

        /// <summary>Guard a point (plan F9.14; the original's GUARD_AREA): the point is the post's cell centre.</summary>
        Guard = 7,

        /// <summary>Patrol: walk to the point, then on to the next patrol order (plan F9.14; the original's GUARD_AREA_PATROL).</summary>
        Patrol = 8,

        /// <summary>Worship at a site (plan F10.7): the target is the stone head, totem, obelisk, gargoyle or vault.</summary>
        Worship = 9,

        /// <summary>The shaman casts a spell (plan F10.10): point and target as the cast; the spell in <c>Distribution</c>.</summary>
        Cast = 10,

        /// <summary>Attack a unit, a building or everything in an area (plan F11.5; the original's ATTACK_AREA / ATTACK_TARGET).</summary>
        Attack = 11,

        /// <summary>
        /// Preach at a point (plan F11.9; the original's RELIGIOUS_PREACH 17, given on a preacher's arrival, and
        /// AUTO_RELIGIOUS_PREACH 32 with <see cref="OrderFlags.Auto"/>, where it stands).
        /// </summary>
        Preach = 12,

        /// <summary>A spy sets fire to a tree, a plant or a wood pile (plan F11.10; the original's SPY_BURN 13).</summary>
        Burn = 13,

        /// <summary>A spy sets fire to an enemy building (plan F11.10; the original's SABOTAGE 15).</summary>
        Sabotage = 14,

        /// <summary>
        /// The shaman moves the tribe's reincarnation site: the point is the new centre's cell centre.
        /// </summary>
        MoveSite = 15,

        /// <summary>
        /// Get on a vehicle: the target is the vehicle, the point where it was when ordered.
        /// </summary>
        Board = 16,

        /// <summary>Guard the tribe's shaman: follow her and stay near (key <c>G</c>).</summary>
        GuardShaman = 17,
    }
}
