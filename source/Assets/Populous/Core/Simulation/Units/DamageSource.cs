using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Movement;
using Populous.Simulation.Statuses;

namespace Populous.Simulation.Units
{
    /// <summary>Who harms a unit and how it dies if the harm kills: tribe, entity and death definition (−1 = the default death).</summary>
    public readonly struct DamageSource
    {
        /// <summary>A source.</summary>
        public DamageSource(TribeId tribe, EntityId by, int death, bool forced = false)
        {
            Tribe = tribe;
            By = by;
            Death = death;
            Forced = forced;
        }

        /// <summary>Gets through the spell shield (fights, F11).</summary>
        public bool Forced { get; }

        /// <summary>Tribe that harms (neutral for the world).</summary>
        public TribeId Tribe { get; }

        /// <summary>Entity that harms (a caster, an effect…), or none.</summary>
        public EntityId By { get; }

        /// <summary>Death definition index used if the harm kills, or −1.</summary>
        public int Death { get; }
    }
}
