namespace Populous.Spectator
{
    /// <summary>Where an AI squad is in its run, as the spectator tells it (plan F19.7 P3).</summary>
    public enum IntentPhase : byte
    {
        /// <summary>Its people walk to the rally point.</summary>
        Gather = 0,

        /// <summary>It waits at the rally point or outside an opener's danger zone.</summary>
        Hold = 1,

        /// <summary>It marches (or closes up on the way) to its target.</summary>
        March = 2,

        /// <summary>It boards or rides boats or balloons to its target.</summary>
        Ride = 3,

        /// <summary>It fights at the target.</summary>
        Fight = 4,

        /// <summary>It goes home after losing too much.</summary>
        Retreat = 5,
    }
}
