using System;
using Populous.Data.AI;

namespace Populous.AI.Parameters
{
    /// <summary>Indices of the frame's own parameters, resolved once from the catalog (plan F15.2).</summary>
    public sealed class AiFrameParameters
    {
        /// <summary>Resolves the indices.</summary>
        /// <exception cref="System.Collections.Generic.KeyNotFoundException">A parameter is missing from the catalog.</exception>
        public AiFrameParameters(AiParameterCatalog catalog)
        {
            if (catalog == null)
            {
                throw new ArgumentNullException(nameof(catalog));
            }

            TurnTicks = catalog.Require("aiTurnTicks");
            ThinkMultiplier = catalog.Require("thinkMultiplier");
            MaxTasks = catalog.Require("maxTasks");
            ReservedEmergency = catalog.Require("reservedEmergency");
            ReservedTactic = catalog.Require("reservedTactic");
            ReorderDistance = catalog.Require("reorderDistance");
            RetryTurns = catalog.Require("retryTurns");
            MaxRefusals = catalog.Require("maxRefusals");
            TaskTimeoutPercent = catalog.Require("taskTimeoutPercent");
        }

        /// <summary><c>aiTurnTicks</c>.</summary>
        public int TurnTicks { get; }

        /// <summary><c>thinkMultiplier</c>.</summary>
        public int ThinkMultiplier { get; }

        /// <summary><c>maxTasks</c>.</summary>
        public int MaxTasks { get; }

        /// <summary><c>reservedEmergency</c>.</summary>
        public int ReservedEmergency { get; }

        /// <summary><c>reservedTactic</c>.</summary>
        public int ReservedTactic { get; }

        /// <summary><c>reorderDistance</c>.</summary>
        public int ReorderDistance { get; }

        /// <summary><c>retryTurns</c>.</summary>
        public int RetryTurns { get; }

        /// <summary><c>maxRefusals</c>.</summary>
        public int MaxRefusals { get; }

        /// <summary><c>taskTimeoutPercent</c>.</summary>
        public int TaskTimeoutPercent { get; }
    }
}
