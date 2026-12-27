using System;
using Populous.Data.AI;

namespace Populous.AI.Parameters
{
    /// <summary>Indices of the strategist's parameters (plan F15.11a), resolved once from the catalog.</summary>
    public sealed class AiStrategyParameters
    {
        /// <summary>Resolves the indices.</summary>
        /// <exception cref="System.Collections.Generic.KeyNotFoundException">A parameter is missing from the catalog.</exception>
        public AiStrategyParameters(AiParameterCatalog catalog)
        {
            if (catalog == null)
            {
                throw new ArgumentNullException(nameof(catalog));
            }

            Hysteresis = catalog.Require("hysteresis");
            MinCommitTurns = catalog.Require("minCommitTurns");
            MistakeChance = catalog.Require("mistakeChance");
            HoldAttacksUntil = catalog.Require("holdAttacksUntil");
            WhenAttacked = catalog.Require("whenAttacked");
            GrudgeGrowth = catalog.Require("grudgeGrowth");
            GrudgeDecay = catalog.Require("grudgeDecay");
            GiveUpBelow = catalog.Require("giveUpBelow");
            LastStand = catalog.Require("lastStand");
            Surrender = catalog.Require("surrender");
            GiveUpTicks = catalog.Require("giveUpTicks");
            GiveUpAfter = catalog.Require("giveUpAfter");
            GiveUpMost = catalog.Require("giveUpMost");
            GiveUpPeople = catalog.Require("giveUpPeople");
        }

        /// <summary><c>hysteresis</c>.</summary>
        public int Hysteresis { get; }

        /// <summary><c>minCommitTurns</c>.</summary>
        public int MinCommitTurns { get; }

        /// <summary><c>mistakeChance</c>.</summary>
        public int MistakeChance { get; }

        /// <summary><c>holdAttacksUntil</c>.</summary>
        public int HoldAttacksUntil { get; }

        /// <summary><c>whenAttacked</c>.</summary>
        public int WhenAttacked { get; }

        /// <summary><c>grudgeGrowth</c>.</summary>
        public int GrudgeGrowth { get; }

        /// <summary><c>grudgeDecay</c>.</summary>
        public int GrudgeDecay { get; }

        /// <summary><c>giveUpBelow</c>.</summary>
        public int GiveUpBelow { get; }

        /// <summary><c>lastStand</c>.</summary>
        public int LastStand { get; }

        /// <summary><c>surrender</c>.</summary>
        public int Surrender { get; }

        /// <summary><c>giveUpTicks</c>.</summary>
        public int GiveUpTicks { get; }

        /// <summary><c>giveUpAfter</c>.</summary>
        public int GiveUpAfter { get; }

        /// <summary><c>giveUpMost</c>.</summary>
        public int GiveUpMost { get; }

        /// <summary><c>giveUpPeople</c>.</summary>
        public int GiveUpPeople { get; }
    }
}
