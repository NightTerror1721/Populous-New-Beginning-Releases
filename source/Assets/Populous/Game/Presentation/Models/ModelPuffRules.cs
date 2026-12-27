namespace Populous.Presentation.Models
{
    /// <summary>
    /// What the points of a model going down raise where they meet the ground or the sea: dust round a worship site going down
    /// into the ground or coming up, splashes round a sinking building wreck or piece of scenery (flag3 0x200000). View data:
    /// the original's values by default, changeable by a mod.
    /// </summary>
    public sealed class ModelPuffRules
    {
        /// <summary>The cue each puff plays.</summary>
        public string Cue = "rein-rock-debris";

        /// <summary>How far below the level a model point may be and still raise a puff, in height units (−Depth &lt; y − level).</summary>
        public int Depth = 300;

        /// <summary>Highest a model point may be over the level, in height units (y − level &lt; Above).</summary>
        public int Above = 1;

        /// <summary>Most puffs one model starts in a drawn frame.</summary>
        public int PerFrame = 2;

        /// <summary>Side of the square, in units, that holds at most one puff at a time (in the original: position &amp;
        /// 0xff80).</summary>
        public int SquareUnits = 128;

        /// <summary>Turns a puff keeps its square (the effect's life).</summary>
        public int LifeTurns = 20;

        /// <summary>Only on points that are not land: the splashes. The level is then the sea's, 0.</summary>
        public bool OnWater;

        /// <summary>
        /// A worship site's dust: effect 51 <c>REIN_ROCK_DEBRIS</c> (life 20) from points −300 … 0 round the ground under the
        /// site.
        /// </summary>
        public static ModelPuffRules SiteDust() => new ModelPuffRules();

        /// <summary>
        /// A sinking wreck's or scenery's splashes (flag3 0x200000): effect 0x41 <c>SPLASH</c> (16 turns) from the points with
        /// −0xb4 &lt; y &lt; 0x10 round the sea level, on water only.
        /// </summary>
        public static ModelPuffRules SinkingSplash() => new ModelPuffRules
        {
            Cue = "splash",
            Depth = 0xb4,
            Above = 0x10,
            LifeTurns = 16,
            OnWater = true,
        };
    }
}
