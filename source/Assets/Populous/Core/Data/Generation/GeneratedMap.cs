using System;
using System.Collections.Generic;
using Populous.Core.Spatial;
using Populous.Data.Levels;

namespace Populous.Data.Generation
{
    /// <summary>A generated map: an ordinary level and its report (plan F19.6.1).</summary>
    public sealed class GeneratedMap
    {
        /// <summary>A generated map.</summary>
        public GeneratedMap(LevelDefinition level, MapGenReport report, CellCoord viewOrigin, IReadOnlyList<HeadReward> autoHeads = null)
        {
            AutoHeads = autoHeads ?? Array.Empty<HeadReward>();
            Level = level ?? throw new ArgumentNullException(nameof(level));
            Report = report ?? throw new ArgumentNullException(nameof(report));
            ViewOrigin = viewOrigin;
        }

        /// <summary>The level (every seat computer-controlled; the skirmish setup changes controls and rules).</summary>
        public LevelDefinition Level { get; }

        /// <summary>The measures.</summary>
        public MapGenReport Report { get; }

        /// <summary>The seeded shift applied to the whole map so that its look does not start at the generator's origin.</summary>
        public CellCoord ViewOrigin { get; }

        /// <summary>The Auto reward of each stone head, in trigger order (Custom heads too: the editor starts from it).</summary>
        public IReadOnlyList<HeadReward> AutoHeads { get; }
    }
}
