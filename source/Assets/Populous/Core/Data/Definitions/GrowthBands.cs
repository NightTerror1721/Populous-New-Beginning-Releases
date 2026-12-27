using System;
using System.Collections.Generic;
using System.Globalization;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// The <c>economy.growthBands</c> section (plan F9.9, D4): the percent of a hut's growth time used at each population band
    /// of 10 people (the original's <c>SPROG%_POP_BAND_*</c>). A tribe of p people uses band min(last, (p + 1) / 10).
    /// </summary>
    public sealed class GrowthBands : IEquatable<GrowthBands>
    {
        /// <summary>People per band.</summary>
        public const int PeoplePerBand = 10;

        private readonly int[] _percents;

        /// <summary>Bands from <paramref name="percents"/> (one or more, none negative).</summary>
        /// <exception cref="ArgumentException">No band or a negative percent.</exception>
        public GrowthBands(IReadOnlyList<int> percents)
        {
            if (percents == null || percents.Count == 0)
            {
                throw new ArgumentException("economy.growthBands: at least one band expected");
            }

            _percents = new int[percents.Count];
            for (int i = 0; i < _percents.Length; i++)
            {
                _percents[i] = DefinitionId.NotNegative(percents[i], "economy.growthBands", i.ToString(CultureInfo.InvariantCulture));
            }
        }

        /// <summary>The original's bands (constant.dat).</summary>
        public static GrowthBands Original { get; } =
            new GrowthBands(new[] { 30, 35, 40, 50, 60, 70, 80, 90, 100, 110, 120, 130, 140, 150, 160, 170, 180, 190, 195, 200 });

        /// <summary>The percents, band 0 first.</summary>
        public IReadOnlyList<int> Percents => _percents;

        /// <summary>The percent for a tribe of <paramref name="people"/>.</summary>
        public int PercentFor(int people)
        {
            int band = Math.Max(0, people + 1) / PeoplePerBand;
            return _percents[band < _percents.Length ? band : _percents.Length - 1];
        }

        /// <inheritdoc />
        public bool Equals(GrowthBands other)
        {
            if (other == null || other._percents.Length != _percents.Length)
            {
                return false;
            }

            for (int i = 0; i < _percents.Length; i++)
            {
                if (_percents[i] != other._percents[i])
                {
                    return false;
                }
            }

            return true;
        }

        /// <inheritdoc />
        public override bool Equals(object obj) => Equals(obj as GrowthBands);

        /// <inheritdoc />
        public override int GetHashCode() => _percents.Length;
    }
}
