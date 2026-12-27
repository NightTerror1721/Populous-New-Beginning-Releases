using System.Globalization;

namespace Populous.UI.Hud.Announcements
{
    /// <summary>
    /// Ids of the effect strips the announcements draw (imported by the effect sprite importer as declared in
    /// <c>OriginalEffectSprites</c>; a test keeps both in step), with the older strips to fall back on.
    /// </summary>
    public static class AnnounceStrips
    {
        /// <summary>hfx 0x508, 6 frames, in colour 0 (untinted) or a tribe's tint (1 … 8).</summary>
        public static string Sparkle(int colour) => (uint)colour < (uint)Sparkles.Length ? Sparkles[colour] : Make("announce-sparkle-", colour);

        /// <summary>hfx 0x50e, 6 frames, in colour 0 (untinted) or a tribe's tint (1 … 8).</summary>
        public static string SmallSparkle(int colour) => (uint)colour < (uint)Sparks.Length ? Sparks[colour] : Make("announce-spark-", colour);

        /// <summary>hfx 0x13e … 0x141 by age, translucent.</summary>
        public const string Trail = "announce-trail";

        // The ids of colours 0 … 8, made once (drawn every frame).
        private static readonly string[] Sparkles = Ids("announce-sparkle-");
        private static readonly string[] Sparks = Ids("announce-spark-");

        private static string[] Ids(string prefix)
        {
            var ids = new string[9];
            for (int i = 0; i < ids.Length; i++)
            {
                ids[i] = Make(prefix, i);
            }

            return ids;
        }

        private static string Make(string prefix, int colour) => prefix + colour.ToString(CultureInfo.InvariantCulture);

        /// <summary>Fallback of an untinted sparkle (16 frames; the first 6 are the same sprites).</summary>
        public const string OldSparkle = "sparkle";

        /// <summary>Fallback of an untinted small sparkle.</summary>
        public const string OldSmallSparkle = "small-sparkle";

        /// <summary>Fallback of the trail (the same 4 sprites).</summary>
        public const string OldTrail = "smoke-2";
    }
}
