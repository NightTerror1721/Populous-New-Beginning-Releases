using System;
using Populous.Data.AI;

namespace Populous.AI.Parameters
{
    /// <summary>Indices of the map analysis and influence parameters (plan F15.4), resolved once from the catalog.</summary>
    public sealed class AiMapParameters
    {
        /// <summary>Resolves the indices.</summary>
        /// <exception cref="System.Collections.Generic.KeyNotFoundException">A parameter is missing from the catalog.</exception>
        public AiMapParameters(AiParameterCatalog catalog)
        {
            if (catalog == null)
            {
                throw new ArgumentNullException(nameof(catalog));
            }

            AnalysisCellsPerTick = catalog.Require("analysisCellsPerTick");
            ResourceTicks = catalog.Require("resourceTicks");
            FalloffCells = catalog.Require("falloffCells");
            InfluenceTurns = catalog.Require("influenceTurns");
            ChokeWidth = catalog.Require("chokeWidth");
            NeckWidth = catalog.Require("neckWidth");
            ApproachTurns = catalog.Require("approachTurns");
            SpotChecksPerTurn = catalog.Require("spotChecksPerTurn");
            BaseRadiusCells = catalog.Require("baseRadiusCells");
            NarrowCells = catalog.Require("narrowCells");
            UnevenWeight = catalog.Require("unevenWeight");
        }

        /// <summary><c>analysisCellsPerTick</c> (match-wide: the default is used).</summary>
        public int AnalysisCellsPerTick { get; }

        /// <summary><c>resourceTicks</c> (match-wide: the default is used).</summary>
        public int ResourceTicks { get; }

        /// <summary><c>falloffCells</c>.</summary>
        public int FalloffCells { get; }

        /// <summary><c>influenceTurns</c>.</summary>
        public int InfluenceTurns { get; }

        /// <summary><c>chokeWidth</c> (match-wide: the default is used).</summary>
        public int ChokeWidth { get; }

        /// <summary><c>neckWidth</c> (match-wide: the default is used).</summary>
        public int NeckWidth { get; }

        /// <summary><c>approachTurns</c>.</summary>
        public int ApproachTurns { get; }

        /// <summary><c>spotChecksPerTurn</c>.</summary>
        public int SpotChecksPerTurn { get; }

        /// <summary><c>baseRadiusCells</c>.</summary>
        public int BaseRadiusCells { get; }

        /// <summary><c>narrowCells</c>.</summary>
        public int NarrowCells { get; }

        /// <summary><c>unevenWeight</c>.</summary>
        public int UnevenWeight { get; }
    }
}
