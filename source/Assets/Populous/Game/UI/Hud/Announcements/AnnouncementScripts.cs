using System.Collections.Generic;

namespace Populous.UI.Hud.Announcements
{
    /// <summary>
    /// The original's sparkle scripts (the original starters): numbers as the original sets them.
    /// </summary>
    public static class AnnouncementScripts
    {
        private static SparkleStage S(SparkleStageKind kind, int length) => new SparkleStage(kind, length);

        private static ColourStep C(int start, int duration, AnnounceColour colour) => new ColourStep(start, duration, colour);

        /// <summary>Mana found on screen (origin drawn): burst, slow, gather, sweep, fly to the shaman icon.</summary>
        public static readonly SparkleScript ManaOnScreen = new SparkleScript("mana-on-screen", 200, AnnounceColour.RandomTribe,
            new[] { S(SparkleStageKind.Burst, 0), S(SparkleStageKind.Decelerate, 3), S(SparkleStageKind.Attract, 16), S(SparkleStageKind.Sweep, 0), S(SparkleStageKind.Flight, 26) },
            new[] { C(8, 16, AnnounceColour.Plain), C(16, 16, AnnounceColour.Local) }, SparkleCarrier.Origin, true, AnnounceSounds.DiscoveryStart, true);

        /// <summary>Mana found off screen: spray from the origin, gather at the screen centre, sweep, fly.</summary>
        public static readonly SparkleScript ManaOffScreen = new SparkleScript("mana-off-screen", 200, AnnounceColour.RandomTribe,
            new[] { S(SparkleStageKind.Spray, 1), S(SparkleStageKind.Attract, 16), S(SparkleStageKind.Sweep, 0), S(SparkleStageKind.Flight, 26) },
            new[] { C(10, 8, AnnounceColour.Plain), C(16, 16, AnnounceColour.Local) }, SparkleCarrier.ScreenCentre, true, AnnounceSounds.DiscoveryStart, true);

        /// <summary>The spray that goes with a spell or building discovery.</summary>
        public static readonly SparkleScript Companion = new SparkleScript("companion", 200, AnnounceColour.RandomTribe,
            new[] { S(SparkleStageKind.Spray, 1), S(SparkleStageKind.Fade, 20) },
            new[] { C(8, 14, AnnounceColour.Plain) }, SparkleCarrier.Corner, false);

        /// <summary>A shaman death the local tribe took part in: stream, gather, sweep, fly between the panel icons.</summary>
        public static readonly SparkleScript ShamanDeathLocal = new SparkleScript("shaman-death-local", 200, AnnounceColour.Victim,
            new[] { S(SparkleStageKind.Stream, 1), S(SparkleStageKind.Attract, 8), S(SparkleStageKind.Sweep, 0), S(SparkleStageKind.Flight, 22) },
            new[] { C(8, 12, AnnounceColour.Plain), C(16, 10, AnnounceColour.Killer) }, SparkleCarrier.ScreenCentre, true);

        /// <summary>A shaman killed by another tribe: a quick silent stream between the two tribe icons.</summary>
        public static readonly SparkleScript ShamanDeathOthers = new SparkleScript("shaman-death-others", 64, AnnounceColour.Victim,
            new[] { S(SparkleStageKind.Stream, 1), S(SparkleStageKind.FastFlight, 16) },
            new[] { C(3, 3, AnnounceColour.Plain), C(6, 4, AnnounceColour.Killer) }, SparkleCarrier.BesideOrigin, false);

        /// <summary>The skip key's flight: straight to the target now, recoloured to the last colour in 8 steps.</summary>
        public static readonly IReadOnlyList<SparkleStage> SkipStages = new[] { S(SparkleStageKind.Flight, 12) };

        /// <summary>Steps the skip's recolouring lasts.</summary>
        public const int SkipColourSteps = 8;
    }
}
