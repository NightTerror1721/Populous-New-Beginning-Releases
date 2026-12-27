using System;
using System.Collections.Generic;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// The <c>economy.training</c> section: how often a training building updates, the share of each mana update that goes to
    /// training, the flow caps, the refund of a building switched off, the cost bands and the cost of each produced type. Every
    /// key is optional; a missing one keeps the original's.
    /// </summary>
    public sealed class TrainingRules : IntRuleSet
    {
        /// <summary>Keys in file order (the bands and mana rows are apart).</summary>
        public static readonly string[] KeyNames = { "everyTurns", "share256", "flowDivisor", "refundPerUpdate" };

        private static readonly TrainingBand[] OriginalBands =
        {
            new TrainingBand(0, 100), new TrainingBand(4, 125), new TrainingBand(8, 150), new TrainingBand(12, 175), new TrainingBand(16, 200),
            new TrainingBand(21, 250),
        };

        private static readonly TrainingManaRow[] OriginalMana =
        {
            new TrainingManaRow("warrior", 3500), new TrainingManaRow("preacher", 3500), new TrainingManaRow("spy", 4000),
            new TrainingManaRow("firewarrior", 4000),
        };

        private readonly TrainingBand[] _bands;
        private readonly TrainingManaRow[] _mana;

        /// <summary>The rules (values in <see cref="KeyNames"/> order), the bands (ascending <c>from</c>, the first from 0) and the mana rows.</summary>
        /// <exception cref="ArgumentException">A bad value, no band, bands out of order, or two rows for one unit.</exception>
        public TrainingRules(IReadOnlyList<int> values, IReadOnlyList<TrainingBand> bands, IReadOnlyList<TrainingManaRow> mana)
            : base("economy.training", KeyNames, values)
        {
            if (EveryTurns < 1 || Share256 > 256 || FlowDivisor < 1)
            {
                throw new ArgumentException("economy.training: everyTurns ≥ 1, share256 ≤ 256, flowDivisor ≥ 1");
            }

            if (bands == null || bands.Count == 0 || bands[0].From != 0)
            {
                throw new ArgumentException("economy.training.bands: at least one band, the first from 0");
            }

            _bands = new TrainingBand[bands.Count];
            for (int i = 0; i < _bands.Length; i++)
            {
                if (i > 0 && bands[i].From <= bands[i - 1].From)
                {
                    throw new ArgumentException("economy.training.bands: \"from\" must grow");
                }

                _bands[i] = bands[i];
            }

            _mana = new TrainingManaRow[mana?.Count ?? 0];
            for (int i = 0; i < _mana.Length; i++)
            {
                for (int j = 0; j < i; j++)
                {
                    if (_mana[j].Unit == mana[i].Unit)
                    {
                        throw new ArgumentException("economy.training.mana: two rows for \"" + mana[i].Unit + "\"");
                    }
                }

                _mana[i] = mana[i];
            }
        }

        /// <summary>The original's numbers.</summary>
        public static TrainingRules Original { get; } = new TrainingRules(new[] { 16, 128, 32, 100 }, OriginalBands, OriginalMana);

        /// <summary>Turns of the building between two updates of the cost and the ejections (16).</summary>
        public int EveryTurns => Value(0);

        /// <summary>Share of each mana update offered to training, in 256ths (128: the original hard-codes 50 %; <c>MANA_F_TRAINING</c> is unused).</summary>
        public int Share256 => Value(1);

        /// <summary>A building takes at most its cost / this per mana update (32).</summary>
        public int FlowDivisor => Value(2);

        /// <summary>Mana a building whose training is off gives back per mana update (100).</summary>
        public int RefundPerUpdate => Value(3);

        /// <summary>The cost bands, lowest first.</summary>
        public IReadOnlyList<TrainingBand> Bands => _bands;

        /// <summary>The mana rows.</summary>
        public IReadOnlyList<TrainingManaRow> Mana => _mana;

        /// <summary>The cost percent when the tribe has <paramref name="count"/> people of the produced type.</summary>
        public int PercentFor(int count)
        {
            int percent = _bands[0].Percent;
            for (int i = 1; i < _bands.Length && count >= _bands[i].From; i++)
            {
                percent = _bands[i].Percent;
            }

            return percent;
        }

        /// <summary>Same numbers, bands and rows.</summary>
        public bool SameAs(TrainingRules other)
        {
            if (!Equals(other) || other._bands.Length != _bands.Length || other._mana.Length != _mana.Length)
            {
                return false;
            }

            for (int i = 0; i < _bands.Length; i++)
            {
                if (_bands[i].From != other._bands[i].From || _bands[i].Percent != other._bands[i].Percent)
                {
                    return false;
                }
            }

            for (int i = 0; i < _mana.Length; i++)
            {
                if (_mana[i].Unit != other._mana[i].Unit || _mana[i].Mana != other._mana[i].Mana)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
