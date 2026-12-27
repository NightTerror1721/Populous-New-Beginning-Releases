namespace Populous.Data.Skirmish
{
    /// <summary>Who plays a skirmish seat (plan F19.5.1).</summary>
    public enum SeatControl : byte
    {
        /// <summary>Nobody: the site is emptied (Q3).</summary>
        Closed = 0,

        /// <summary>The local player.</summary>
        Human = 1,

        /// <summary>The standard AI with a character and a skill (D7, P2).</summary>
        Computer = 2,
    }
}
