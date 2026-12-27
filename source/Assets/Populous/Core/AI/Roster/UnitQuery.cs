namespace Populous.AI.Roster
{
    /// <summary>
    /// Which of the tribe's units a picker may take (<see cref="OwnUnits.Matches"/>): the availability policy every manager
    /// shares. Always: alive (<c>LifeMachine.CanTakeOrders</c>), not a soul, unclaimed, outside or resting in an own hut.
    /// </summary>
    public struct UnitQuery
    {
        /// <summary>Roles accepted.</summary>
        public UnitRoleMask Roles;

        /// <summary>Units resting in own huts are accepted (an order brings them out).</summary>
        public bool Resting;

        /// <summary>Hut keepers are accepted too (only defence in danger).</summary>
        public bool Keepers;

        /// <summary>Units with orders are accepted too.</summary>
        public bool Busy;

        /// <summary>Units carrying wood are accepted too.</summary>
        public bool WoodCarriers;

        /// <summary>Distance, in units, added to a resting unit when ranking by distance (<see cref="OwnUnits.Nearest"/>).</summary>
        public int RestingPenalty;

        /// <summary>Idle units of <paramref name="roles"/>, outside or resting in a hut, not carrying wood, keepers left.</summary>
        public static UnitQuery Idle(UnitRoleMask roles, int restingPenalty) =>
            new UnitQuery { Roles = roles, Resting = true, RestingPenalty = restingPenalty };
    }
}
