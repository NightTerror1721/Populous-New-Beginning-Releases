using System;
using Populous.Data.AI;

namespace Populous.AI.Parameters
{
    /// <summary>Indices of the Terrain manager's parameters (plan F15.9b), resolved once from the catalog.</summary>
    public sealed class AiTerrainParameters
    {
        /// <summary>Resolves the indices.</summary>
        /// <exception cref="System.Collections.Generic.KeyNotFoundException">A parameter is missing from the catalog.</exception>
        public AiTerrainParameters(AiParameterCatalog catalog)
        {
            if (catalog == null)
            {
                throw new ArgumentNullException(nameof(catalog));
            }

            Bridges = catalog.Require("bridges");
            MaxTerrainPlans = catalog.Require("maxTerrainPlans");
            Cuts = catalog.Require("cuts");
            Swamps = catalog.Require("swamps");
            Flatten = catalog.Require("flatten");
            RepairCuts = catalog.Require("repairCuts");
        }

        /// <summary><c>bridges</c>.</summary>
        public int Bridges { get; }

        /// <summary><c>maxTerrainPlans</c>.</summary>
        public int MaxTerrainPlans { get; }

        /// <summary><c>cuts</c>.</summary>
        public int Cuts { get; }

        /// <summary><c>swamps</c>.</summary>
        public int Swamps { get; }

        /// <summary><c>flatten</c>.</summary>
        public int Flatten { get; }

        /// <summary><c>repairCuts</c>.</summary>
        public int RepairCuts { get; }
    }
}
