namespace Populous.AI.Squads
{
    /// <summary>Where a squad is in its run (design module <c>squads</c>, part <c>SquadState</c>; Embark and Ride: plan F15.10b).</summary>
    public enum SquadState : byte
    {
        /// <summary>Members walk to the rally point.</summary>
        Gather = 0,

        /// <summary>The group marches to the target.</summary>
        Move = 1,

        /// <summary>The march stopped while the spread-out members close up.</summary>
        Regroup = 2,

        /// <summary>Fighting at the target.</summary>
        Engage = 3,

        /// <summary>Walking home after losing too much strength.</summary>
        Retreat = 4,

        /// <summary>Finished.</summary>
        Done = 5,

        /// <summary>Holding outside the opener's danger zone until it was cast and its danger is over (plan F15.9c).</summary>
        Hold = 6,
        /// <summary>A Boat or Balloon wave boards its vehicles (plan F15.10b).</summary>
        Embark = 7,
        /// <summary>Riding to the target; the riders jump out at the landing and walk on (plan F15.10b).</summary>
        Ride = 8,
    }
}
