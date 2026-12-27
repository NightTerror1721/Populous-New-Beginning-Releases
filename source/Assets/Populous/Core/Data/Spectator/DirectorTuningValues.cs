namespace Populous.Data.Spectator
{
    /// <summary>
    /// The spectator director's numbers (<c>director.json</c> <c>tuning</c>, plan F19.7 §3.3–3.4) as plain fields, to build a
    /// <see cref="DirectorTuning"/>. Times are real milliseconds, scores interest points, factors per mille.
    /// </summary>
    public struct DirectorTuningValues
    {
        /// <summary>A hotspot needs this effective score to be shown (below: tour of the bases).</summary>
        public int MinScore;

        /// <summary>A shown hotspot below this is left once the minimum dwell has passed.</summary>
        public int ExitScore;

        /// <summary>Shortest time on one shot (forced kinds excepted).</summary>
        public int DwellMinMs;

        /// <summary>Longest time on one shot.</summary>
        public int DwellMaxMs;

        /// <summary>Another hotspot takes over when its score is above the current one's × this ‰ …</summary>
        public int SwitchFactor;

        /// <summary>… plus this many points.</summary>
        public int SwitchCost;

        /// <summary>After camera input the director waits this long without input before it drives again.</summary>
        public int ManualIdleMs;

        /// <summary>Time on each base while touring.</summary>
        public int TourDwellMs;

        /// <summary>Shortest time between two forced cuts (a forced kind interrupts any other shot).</summary>
        public int ForcedGapMs;

        /// <summary>An event joins a hotspot of its group this many cells away or closer (wrapped map).</summary>
        public int MergeCells;

        /// <summary>Hotspots kept at once (the weakest makes room).</summary>
        public int MaxHotspots;

        /// <summary>A place shown within this time counts as seen …</summary>
        public int NoveltyMs;

        /// <summary>… and its hotspots score × this ‰.</summary>
        public int Novelty;

        /// <summary>A hotspot's score never goes above this (a long battle must not hold the camera for ever).</summary>
        public int MaxScore;

        /// <summary>The event feed skips a line equal to one shown this recently (same kind, tribes and detail).</summary>
        public int FeedGapMs;
    }
}
