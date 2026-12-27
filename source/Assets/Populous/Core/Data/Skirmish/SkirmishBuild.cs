using System;
using System.Collections.Generic;
using Populous.Data.Levels;

namespace Populous.Data.Skirmish
{
    /// <summary>What <see cref="SkirmishLevelBuilder.Build"/> makes: an ordinary level and the AI of its computer seats.</summary>
    public sealed class SkirmishBuild
    {
        private readonly AiSeat[] _aiSeats;
        private readonly int[] _missing;

        /// <summary>A build.</summary>
        public SkirmishBuild(LevelDefinition level, IReadOnlyList<AiSeat> aiSeats, string specialSpell, IReadOnlyList<int> missingBuildings = null,
            int gargoyleSpreadPercent = NoGargoyle, bool gargoyleMissing = false)
        {
            GargoyleSpreadPercent = gargoyleSpreadPercent;
            GargoyleMissing = gargoyleMissing;
            _missing = new int[missingBuildings?.Count ?? 0];
            for (int i = 0; i < _missing.Length; i++)
            {
                _missing[i] = missingBuildings[i];
            }

            Level = level ?? throw new ArgumentNullException(nameof(level));
            _aiSeats = new AiSeat[aiSeats?.Count ?? 0];
            for (int i = 0; i < _aiSeats.Length; i++)
            {
                _aiSeats[i] = aiSeats[i];
            }

            SpecialSpell = specialSpell;
        }

        /// <summary><see cref="GargoyleSpreadPercent"/> when no victory gargoyle was placed.</summary>
        public const int NoGargoyle = -1;

        /// <summary>The placed victory gargoyle's distance spread in % (plan F19.6 §9.4), or <see cref="NoGargoyle"/>.</summary>
        public int GargoyleSpreadPercent { get; }

        /// <summary>True when the setup asked for a victory gargoyle and no cell qualified.</summary>
        public bool GargoyleMissing { get; }

        /// <summary>The level to play.</summary>
        public LevelDefinition Level { get; }

        /// <summary>Computer seats, seat order.</summary>
        public IReadOnlyList<AiSeat> AiSeats => _aiSeats;

        /// <summary>The general special spell the build resolved (a drawn one included), or null.</summary>
        public string SpecialSpell { get; }

        /// <summary>Start buildings of seat k (index k − 1) that found no room round its site (plan F19.6 §9.3).</summary>
        public int MissingBuildings(int seat) => seat >= 1 && seat <= _missing.Length ? _missing[seat - 1] : 0;
    }
}
