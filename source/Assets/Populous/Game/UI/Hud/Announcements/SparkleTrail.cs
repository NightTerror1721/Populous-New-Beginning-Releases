using UnityEngine;

namespace Populous.UI.Hud.Announcements
{
    /// <summary>
    /// One of the four trail snapshots: every step the live sparkles' places are copied into the next slot; the older slots
    /// keep drifting (speed × 6 / 16 a step) unless taken in flight, and draw hfx 0x13e + age.
    /// </summary>
    public sealed class SparkleTrail
    {
        /// <summary>Positions.</summary>
        public readonly Vector2Int[] Position = new Vector2Int[SparkleSequence.MaxSparkles];

        /// <summary>Positions before the last step.</summary>
        public readonly Vector2Int[] Previous = new Vector2Int[SparkleSequence.MaxSparkles];

        /// <summary>Headings.</summary>
        public readonly int[] Heading = new int[SparkleSequence.MaxSparkles];

        /// <summary>Speeds.</summary>
        public readonly int[] Speed = new int[SparkleSequence.MaxSparkles];

        /// <summary>Entries.</summary>
        public int Count;

        /// <summary>Steps since taken (0 … 3).</summary>
        public int Age;

        /// <summary>Taken in flight: it stays put.</summary>
        public bool Frozen;
    }
}
