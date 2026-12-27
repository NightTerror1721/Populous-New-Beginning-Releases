using System;
using Populous.Data.AI;

namespace Populous.AI.Parameters
{
    /// <summary>Indices of the Transport manager's parameters (plan F15.10), resolved once from the catalog.</summary>
    public sealed class AiTransportParameters
    {
        /// <summary>Resolves the indices.</summary>
        /// <exception cref="System.Collections.Generic.KeyNotFoundException">A parameter is missing from the catalog.</exception>
        public AiTransportParameters(AiParameterCatalog catalog)
        {
            if (catalog == null)
            {
                throw new ArgumentNullException(nameof(catalog));
            }

            PeoplePerBoat = catalog.Require("peoplePerBoat");
            PeoplePerBalloon = catalog.Require("peoplePerBalloon");
            MaxVehicles = catalog.Require("maxVehicles");
            FetchFar = catalog.Require("fetchFar");
        }

        /// <summary><c>peoplePerBoat</c>.</summary>
        public int PeoplePerBoat { get; }

        /// <summary><c>peoplePerBalloon</c>.</summary>
        public int PeoplePerBalloon { get; }

        /// <summary><c>maxVehicles</c>.</summary>
        public int MaxVehicles { get; }

        /// <summary><c>fetchFar</c>.</summary>
        public int FetchFar { get; }
    }
}
