using System;
using Populous.Core.Identity;
using Populous.Data.Levels;
using Populous.Simulation.Effects;
using Populous.Simulation.Events;
using Populous.Simulation.Loop;
using Populous.Simulation.Pieces;

namespace Populous.Simulation.Triggers
{
    /// <summary>Events of triggers and rewards (plan F10 §3.4).</summary>
    public static class TriggerEvents
    {
        /// <summary><c>trigger.fired</c>: A trigger, B tribe.</summary>
        public static readonly SimEventKind Fired = new SimEventKind(631);

        /// <summary><c>trigger.spent</c>: A trigger.</summary>
        public static readonly SimEventKind Spent = new SimEventKind(632);

        /// <summary><c>reward.given</c>: A tribe, B reward piece, C definition, D count.</summary>
        public static readonly SimEventKind RewardGiven = new SimEventKind(640);

        /// <summary><c>match.won-by-trigger</c>: A tribe that won by a trigger's <c>win-match</c> (plan F19.6 §9.4), B trigger + 1.</summary>
        public static readonly SimEventKind MatchWonByTrigger = new SimEventKind(641);
    }
}
