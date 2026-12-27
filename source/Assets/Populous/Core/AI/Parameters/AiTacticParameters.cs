using System;
using Populous.Data.AI;

namespace Populous.AI.Parameters
{
    /// <summary>Indices of the tactics' parameters (plan F15.11b), resolved once from the catalog.</summary>
    public sealed class AiTacticParameters
    {
        /// <summary>Resolves the indices.</summary>
        /// <exception cref="System.Collections.Generic.KeyNotFoundException">A parameter is missing from the catalog.</exception>
        public AiTacticParameters(AiParameterCatalog catalog)
        {
            if (catalog == null)
            {
                throw new ArgumentNullException(nameof(catalog));
            }

            MaxTactics = catalog.Require("maxTactics");
            TacticTier = catalog.Require("tacticTier");
            AdaptRate = catalog.Require("adaptRate");
            TacticOffList = catalog.Require("tacticOffList");
        }

        /// <summary><c>maxTactics</c>.</summary>
        public int MaxTactics { get; }

        /// <summary><c>tacticTier</c>.</summary>
        public int TacticTier { get; }

        /// <summary><c>adaptRate</c>.</summary>
        public int AdaptRate { get; }

        /// <summary><c>tacticOffList</c>.</summary>
        public int TacticOffList { get; }
    }
}
