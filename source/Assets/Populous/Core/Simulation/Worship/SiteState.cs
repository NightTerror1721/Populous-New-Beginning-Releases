namespace Populous.Simulation.Worship
{
    /// <summary>
    /// The state of a worship site bound to a trigger (plan F12.5, D4), read from its trigger each turn: what the site's look
    /// shows and when it lowers or rises (§5).
    /// </summary>
    public enum SiteState : byte
    {
        /// <summary>Its trigger is inactive or spent (the look holds its first frame).</summary>
        Idle = 0,

        /// <summary>Its trigger watches and nobody worships.</summary>
        Active = 1,

        /// <summary>Someone counts as worshipping.</summary>
        Worshipped = 2,

        /// <summary>Met and waiting for the fire delay (the obelisk lights up for 51 turns).</summary>
        Lit = 3,

        /// <summary>Going down into the ground (F12.5.4).</summary>
        Lowering = 4,

        /// <summary>Coming up from the ground (F12.5.4).</summary>
        Rising = 5,

        /// <summary>The site is gone.</summary>
        Gone = 6,
    }
}
