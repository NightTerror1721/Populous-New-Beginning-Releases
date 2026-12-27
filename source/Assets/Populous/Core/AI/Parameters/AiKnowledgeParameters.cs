using System;
using Populous.Data.AI;

namespace Populous.AI.Parameters
{
    /// <summary>Indices of the knowledge modules' parameters (plan F15.3: perception, capabilities, valuation, threats), resolved once from the catalog.</summary>
    public sealed class AiKnowledgeParameters
    {
        /// <summary>Resolves the indices.</summary>
        /// <exception cref="System.Collections.Generic.KeyNotFoundException">A parameter is missing from the catalog.</exception>
        public AiKnowledgeParameters(AiParameterCatalog catalog)
        {
            if (catalog == null)
            {
                throw new ArgumentNullException(nameof(catalog));
            }

            MemoryTicks = catalog.Require("memoryTicks");
            SightCells = catalog.Require("sightCells");
            SightTurns = catalog.Require("sightTurns");
            SeeThroughFog = catalog.Require("seeThroughFog");
            CapabilityTurns = catalog.Require("capabilityTurns");
            ValueBrave = catalog.Require("valueBrave");
            ValueWood = catalog.Require("valueWood");
            LastOfKind = catalog.Require("lastOfKind");
            CapabilityValue = catalog.Require("capabilityValue");
            ShamanBase = catalog.Require("shamanBase");
            BattleSharpness = catalog.Require("battleSharpness");
            ValuationNoise = catalog.Require("valuationNoise");
            ValuationTurns = catalog.Require("valuationTurns");
            ShamanSpellPower = catalog.Require("shamanSpellPower");
            WatchCells = catalog.Require("watchCells");
            TerritoryCells = catalog.Require("territoryCells");
            WarnCells = catalog.Require("warnCells");
            ThreatMemoryTicks = catalog.Require("threatMemoryTicks");
            IntrusionSeverity = catalog.Require("intrusionSeverity");
            ReachCells = catalog.Require("reachCells");
            MergeRadius = catalog.Require("mergeRadius");
            DecayPerTurn = catalog.Require("decayPerTurn");
            ReactionDelay = catalog.Require("reactionDelay");
            SeverityRef = catalog.Require("severityRef");
            UrgencyFalloff = catalog.Require("urgencyFalloff");
        }

        /// <summary><c>memoryTicks</c>.</summary>
        public int MemoryTicks { get; }

        /// <summary><c>sightCells</c>.</summary>
        public int SightCells { get; }

        /// <summary><c>sightTurns</c>.</summary>
        public int SightTurns { get; }

        /// <summary><c>seeThroughFog</c>.</summary>
        public int SeeThroughFog { get; }

        /// <summary><c>capabilityTurns</c>.</summary>
        public int CapabilityTurns { get; }

        /// <summary><c>valueBrave</c>.</summary>
        public int ValueBrave { get; }

        /// <summary><c>valueWood</c>.</summary>
        public int ValueWood { get; }

        /// <summary><c>lastOfKind</c>.</summary>
        public int LastOfKind { get; }

        /// <summary><c>capabilityValue</c>.</summary>
        public int CapabilityValue { get; }

        /// <summary><c>shamanBase</c>.</summary>
        public int ShamanBase { get; }

        /// <summary><c>battleSharpness</c>.</summary>
        public int BattleSharpness { get; }

        /// <summary><c>valuationNoise</c>.</summary>
        public int ValuationNoise { get; }

        /// <summary><c>valuationTurns</c>.</summary>
        public int ValuationTurns { get; }

        /// <summary><c>shamanSpellPower</c>.</summary>
        public int ShamanSpellPower { get; }

        /// <summary><c>territoryCells</c>.</summary>
        public int TerritoryCells { get; }

        /// <summary><c>warnCells</c>.</summary>
        public int WarnCells { get; }

        /// <summary><c>threatMemoryTicks</c>.</summary>
        public int ThreatMemoryTicks { get; }

        /// <summary><c>intrusionSeverity</c>.</summary>
        public int IntrusionSeverity { get; }

        /// <summary><c>watchCells</c>.</summary>
        public int WatchCells { get; }

        /// <summary><c>reachCells</c>.</summary>
        public int ReachCells { get; }

        /// <summary><c>mergeRadius</c>.</summary>
        public int MergeRadius { get; }

        /// <summary><c>decayPerTurn</c>.</summary>
        public int DecayPerTurn { get; }

        /// <summary><c>reactionDelay</c>.</summary>
        public int ReactionDelay { get; }

        /// <summary><c>severityRef</c>.</summary>
        public int SeverityRef { get; }

        /// <summary><c>urgencyFalloff</c>.</summary>
        public int UrgencyFalloff { get; }
    }
}
