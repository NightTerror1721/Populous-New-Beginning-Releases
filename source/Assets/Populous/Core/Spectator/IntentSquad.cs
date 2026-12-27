using Populous.Core.Identity;
using Populous.Core.Spatial;

namespace Populous.Spectator
{
    /// <summary>One AI squad as the spectator sees it (plan F19.7 P3): a copy taken through <see cref="IAiIntentView"/>.</summary>
    public struct IntentSquad
    {
        /// <summary>Stable id while the squad lives (its task's id).</summary>
        public uint Id;

        /// <summary>What it is for.</summary>
        public IntentSquadKind Kind;

        /// <summary>Where it is in its run.</summary>
        public IntentPhase Phase;

        /// <summary>Centre of its people at the AI's last step (its rally point before it set off).</summary>
        public WorldCoord Centre;

        /// <summary>Where it goes and fights.</summary>
        public WorldCoord Target;

        /// <summary>The tribe it fights, or neutral.</summary>
        public TribeId Enemy;

        /// <summary>Its people.</summary>
        public int Units;

        /// <summary>The spell cast on the target before the troops go in (spell book index), or <see cref="AiPlan.NoSpell"/>.</summary>
        public int Opener;

        /// <summary>True for a wave against a tribe (assault, raid, finish).</summary>
        public readonly bool IsAttack => Kind == IntentSquadKind.Assault || Kind == IntentSquadKind.Raid || Kind == IntentSquadKind.Finish;
    }
}
