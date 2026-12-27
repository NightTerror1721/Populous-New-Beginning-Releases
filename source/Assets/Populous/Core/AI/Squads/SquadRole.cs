namespace Populous.AI.Squads
{
    /// <summary>What a squad is for (design module <c>squads</c>, part <c>Squad</c>).</summary>
    public enum SquadRole : byte
    {
        /// <summary>A wave against a target.</summary>
        Assault = 0,

        /// <summary>A small fast strike.</summary>
        Raid = 1,

        /// <summary>Guards another squad or the shaman.</summary>
        Escort = 2,

        /// <summary>Holds a place.</summary>
        Guard = 3,

        /// <summary>Answers a threat at home.</summary>
        Defence = 4,

        /// <summary>A mission (sabotage, preaching, send-all).</summary>
        Mission = 5,

        /// <summary>A wave at a beaten tribe (pressRatio): retreats later, sweeps their whole base.</summary>
        Finish = 6,
    }
}
