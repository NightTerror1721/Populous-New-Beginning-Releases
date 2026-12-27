namespace Populous.UI.Hud.Announcements
{
    /// <summary>What a stage of the sparkle sequence does (switch on kind − 1).</summary>
    public enum SparkleStageKind : byte
    {
        /// <summary>Nothing.</summary>
        None = 0,

        /// <summary>All sparkles burst from the origin (speed 14–27, any heading); one step.</summary>
        Burst = 1,

        /// <summary>Speeds fall by each sparkle's factor, down to 12.</summary>
        Decelerate = 2,

        /// <summary>Steer to the carrier.</summary>
        Attract = 3,

        /// <summary>Steer to the carrier while it sweeps right 8 px a step; ends past 2.5 · (view width / 8).</summary>
        Sweep = 4,

        /// <summary>Fly to the target: sound, twinkle at step 4, rings and the grant at step 10.</summary>
        Flight = 5,

        /// <summary>Stream count / length sparkles a step from the origin towards the carrier; rings and twinkle at the origin.</summary>
        Stream = 6,

        /// <summary>Spray every sparkle at once from the origin towards the carrier.</summary>
        Spray = 7,

        /// <summary>Put out count / length sparkles a step.</summary>
        Fade = 8,

        /// <summary>Steer to the view centre.</summary>
        Centre = 9,

        /// <summary>A flight that turns faster, silent, no grant.</summary>
        FastFlight = 10,
    }
}
