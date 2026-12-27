using System;

namespace Populous.Data.Spectator
{
    /// <summary>The spectator director's numbers, checked (see <see cref="DirectorTuningValues"/> for each one).</summary>
    public sealed class DirectorTuning
    {
        /// <summary>Tuning from <paramref name="values"/>.</summary>
        /// <exception cref="ArgumentOutOfRangeException">A value is out of its range.</exception>
        public DirectorTuning(in DirectorTuningValues values)
        {
            MinScore = Check(values.MinScore, 1, 1000000, nameof(values.MinScore));
            ExitScore = Check(values.ExitScore, 0, MinScore, nameof(values.ExitScore));
            DwellMinMs = Check(values.DwellMinMs, 0, 600000, nameof(values.DwellMinMs));
            DwellMaxMs = Check(values.DwellMaxMs, DwellMinMs, 600000, nameof(values.DwellMaxMs));
            SwitchFactor = Check(values.SwitchFactor, 1000, 10000, nameof(values.SwitchFactor));
            SwitchCost = Check(values.SwitchCost, 0, 1000000, nameof(values.SwitchCost));
            ManualIdleMs = Check(values.ManualIdleMs, 0, 600000, nameof(values.ManualIdleMs));
            TourDwellMs = Check(values.TourDwellMs, 1000, 600000, nameof(values.TourDwellMs));
            ForcedGapMs = Check(values.ForcedGapMs, 0, 600000, nameof(values.ForcedGapMs));
            MergeCells = Check(values.MergeCells, 0, 64, nameof(values.MergeCells));
            MaxHotspots = Check(values.MaxHotspots, 1, 256, nameof(values.MaxHotspots));
            NoveltyMs = Check(values.NoveltyMs, 0, 3600000, nameof(values.NoveltyMs));
            Novelty = Check(values.Novelty, 0, 1000, nameof(values.Novelty));
            MaxScore = Check(values.MaxScore, MinScore, 1000000, nameof(values.MaxScore));
            FeedGapMs = Check(values.FeedGapMs, 0, 600000, nameof(values.FeedGapMs));
        }

        /// <summary>Default tuning (the committed file's values).</summary>
        public static DirectorTuning Default { get; } = new DirectorTuning(new DirectorTuningValues
        {
            MinScore = 150, ExitScore = 60, DwellMinMs = 6000, DwellMaxMs = 25000, SwitchFactor = 1400, SwitchCost = 50,
            ManualIdleMs = 8000, TourDwellMs = 30000, ForcedGapMs = 3000, MergeCells = 6, MaxHotspots = 32, NoveltyMs = 60000,
            Novelty = 500, MaxScore = 5000, FeedGapMs = 8000,
        });

        /// <inheritdoc cref="DirectorTuningValues.MinScore"/>
        public int MinScore { get; }

        /// <inheritdoc cref="DirectorTuningValues.ExitScore"/>
        public int ExitScore { get; }

        /// <inheritdoc cref="DirectorTuningValues.DwellMinMs"/>
        public int DwellMinMs { get; }

        /// <inheritdoc cref="DirectorTuningValues.DwellMaxMs"/>
        public int DwellMaxMs { get; }

        /// <inheritdoc cref="DirectorTuningValues.SwitchFactor"/>
        public int SwitchFactor { get; }

        /// <inheritdoc cref="DirectorTuningValues.SwitchCost"/>
        public int SwitchCost { get; }

        /// <inheritdoc cref="DirectorTuningValues.ManualIdleMs"/>
        public int ManualIdleMs { get; }

        /// <inheritdoc cref="DirectorTuningValues.TourDwellMs"/>
        public int TourDwellMs { get; }

        /// <inheritdoc cref="DirectorTuningValues.ForcedGapMs"/>
        public int ForcedGapMs { get; }

        /// <inheritdoc cref="DirectorTuningValues.MergeCells"/>
        public int MergeCells { get; }

        /// <inheritdoc cref="DirectorTuningValues.MaxHotspots"/>
        public int MaxHotspots { get; }

        /// <inheritdoc cref="DirectorTuningValues.NoveltyMs"/>
        public int NoveltyMs { get; }

        /// <inheritdoc cref="DirectorTuningValues.Novelty"/>
        public int Novelty { get; }

        /// <inheritdoc cref="DirectorTuningValues.MaxScore"/>
        public int MaxScore { get; }

        /// <inheritdoc cref="DirectorTuningValues.FeedGapMs"/>
        public int FeedGapMs { get; }

        /// <summary>These values as fields.</summary>
        public DirectorTuningValues ToValues() => new DirectorTuningValues
        {
            MinScore = MinScore, ExitScore = ExitScore, DwellMinMs = DwellMinMs, DwellMaxMs = DwellMaxMs, SwitchFactor = SwitchFactor,
            SwitchCost = SwitchCost, ManualIdleMs = ManualIdleMs, TourDwellMs = TourDwellMs, ForcedGapMs = ForcedGapMs,
            MergeCells = MergeCells, MaxHotspots = MaxHotspots, NoveltyMs = NoveltyMs, Novelty = Novelty, MaxScore = MaxScore,
            FeedGapMs = FeedGapMs,
        };

        private static int Check(int value, int min, int max, string name)
        {
            if (value < min || value > max)
            {
                throw new ArgumentOutOfRangeException(name, value, name + " must be " + min + " … " + max);
            }

            return value;
        }
    }
}
