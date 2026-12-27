namespace Populous.Simulation.Movement
{
    /// <summary>
    /// The original's formation numbers (research Movement §6): places in world units relative to the formation point, x to the
    /// right of its heading, z ahead of it. Members per group, rows spacing and the too-far distance come from <c>avoidance</c>
    /// in the content; the pace, catch-up and place slack from the movement profile.
    /// </summary>
    public static class FormationRules
    {
        /// <summary>Turns into the walk before a group forms (the original joins or creates every 24 turns of walking).</summary>
        public const int FormAfterTurns = 24;

        /// <summary>Distance to the goal under which the group breaks up and everyone walks to the goal on its own (16 cells).</summary>
        public const int NearGoalUnits = 16 * 256;

        /// <summary>A member whose own waypoint is farther than this ...</summary>
        public const int LeaveDistance = 567;

        /// <summary>... and whose route turns away by at least this many steps (20°) leaves.</summary>
        public const int LeaveAngle = 114;

        /// <summary>Turns before the first layout check, plus a random 0 … <see cref="LayoutCheckJitter"/> − 1.</summary>
        public const int LayoutCheckTurns = 24;

        /// <summary>Random part of the layout check delay.</summary>
        public const int LayoutCheckJitter = 8;

        /// <summary>One chance in this many to switch to the wedge at a check.</summary>
        public const int WedgeChanceOneIn = 8;

        /// <summary>Turns the wedge lasts before the rows come back.</summary>
        public const int WedgeTurns = 64;

        /// <summary>Rows of the default layout.</summary>
        public const int Rows = 4;

        /// <summary>The wedge: 12 places (x, z) in sixteenths of a place step, already × 16.</summary>
        public static readonly short[] Wedge =
        {
            0, 0, -128, -128, 128, -128, -256, -256, 256, -256, -384, -384, 384, -384,
            0, -384, -128, -384, 128, -384, -256, -384, 256, -384,
        };
    }
}
