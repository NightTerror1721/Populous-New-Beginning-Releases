namespace Populous.AI.Operations
{
    /// <summary>What a <see cref="DefencePost"/> is (plan F15.7b, design module <c>defence</c>).</summary>
    public enum DefencePostKind : byte
    {
        /// <summary>Units guard one cell (chokes, approaches, the settlement).</summary>
        Guard = 0,

        /// <summary>Units walk between two cells (a patrol: two guard orders in a row).</summary>
        Patrol = 1,

        /// <summary>One unit garrisons a tower.</summary>
        Tower = 2,
    }
}
