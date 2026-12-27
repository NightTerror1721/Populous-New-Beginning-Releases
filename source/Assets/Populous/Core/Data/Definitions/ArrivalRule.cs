namespace Populous.Data.Definitions
{
    /// <summary>How a mover arrives (plan F7, D26).</summary>
    public enum ArrivalRule : byte
    {
        /// <summary>People: a waiting space, up to 6 per cell on a ring by count.</summary>
        SharedCell = 0,

        /// <summary>The shaman: stops within a radius of the goal.</summary>
        StopNear = 1,

        /// <summary>Preachers: a cell of their own, at its centre.</summary>
        OwnCellCentre = 2,

        /// <summary>Vessels in open water and flyers: stop at the goal.</summary>
        StopAtGoal = 3,

        /// <summary>A vessel going to a shore node: moor against the shore.</summary>
        Moor = 4,
    }
}
