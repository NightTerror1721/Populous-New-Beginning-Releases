using Populous.Core.Identity;
using Populous.Data.AI;

namespace Populous.Spectator
{
    /// <summary>
    /// What one tribe's AI is after, read through <see cref="IAiIntentView"/> for the spectator's plan line and tribe card
    /// (plan F19.7 P9/P10). A copy: reading it changes nothing in the match.
    /// </summary>
    public struct AiPlan
    {
        /// <summary>Spell index meaning "none".</summary>
        public const int NoSpell = -1;

        /// <summary>Where the AI stands.</summary>
        public AiPlanStance Stance;

        /// <summary>True when <see cref="Goal"/> holds a goal.</summary>
        public bool HasGoal;

        /// <summary>The military goal in force, else the economic one.</summary>
        public AiGoal Goal;

        /// <summary>The tribe it means to attack, or neutral.</summary>
        public TribeId Target;

        /// <summary>Live attack waves (assault, raid, finish) past their rally point.</summary>
        public int Attacks;

        /// <summary>People in those waves.</summary>
        public int Marching;

        /// <summary>The spell it charges now (spell book index), or <see cref="NoSpell"/>.</summary>
        public int Charging;
    }
}
