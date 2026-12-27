using System;
using System.Collections.Generic;
using Populous.Data.Definitions;
using Populous.Simulation.Effects;
using Populous.Simulation.Statuses;

namespace Populous.Simulation.Pieces
{
    /// <summary>The compiled numbers of a spell (plan F10.9–F10.11) that pieces and systems read.</summary>
    public sealed class CompiledSpell
    {
        internal CompiledSpell(int[] impact, int casterShot, int skyShot, uint tags)
        {
            ImpactEffects = impact;
            CasterShot = casterShot;
            SkyShot = skyShot;
            Tags = tags;
        }

        /// <summary>Effect indices spawned at the impact.</summary>
        public int[] ImpactEffects { get; }

        /// <summary>Projectile index of the shaman's shot, or −1.</summary>
        public int CasterShot { get; }

        /// <summary>Projectile index of the sky shot, or −1.</summary>
        public int SkyShot { get; }

        /// <summary>Tag mask.</summary>
        public uint Tags { get; }
    }
}
