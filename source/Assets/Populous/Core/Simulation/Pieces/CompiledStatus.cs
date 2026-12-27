using System;
using System.Collections.Generic;
using Populous.Data.Definitions;
using Populous.Simulation.Effects;
using Populous.Simulation.Statuses;

namespace Populous.Simulation.Pieces
{
    /// <summary>A compiled status (plan F10.4): duration, stacking, the mask and numbers of its modifiers, cue and end actions.</summary>
    public sealed class CompiledStatus
    {
        internal CompiledStatus(string id, int turns, StatusStackingRule stacking, uint mask, int[] percents, uint reboundTags, uint immuneTags,
            int cue, int endActions)
        {
            Id = id;
            Turns = turns;
            Stacking = stacking;
            Mask = mask;
            Percents = percents;
            ReboundTags = reboundTags;
            ImmuneTags = immuneTags;
            Cue = cue;
            EndActions = endActions;
        }

        /// <summary>Definition id.</summary>
        public string Id { get; }

        /// <summary>Duration in turns (0 = until removed).</summary>
        public int Turns { get; }

        /// <summary>Stacking rule.</summary>
        public StatusStackingRule Stacking { get; }

        /// <summary>Bit per <see cref="StatusModifierKind"/>.</summary>
        public uint Mask { get; }

        /// <summary>Percent per kind (100 where it does not scale).</summary>
        public int[] Percents { get; }

        /// <summary>Spell tags that rebound.</summary>
        public uint ReboundTags { get; }

        /// <summary>Spell tags it is immune to.</summary>
        public uint ImmuneTags { get; }

        /// <summary>Cue index, or −1.</summary>
        public int Cue { get; }

        /// <summary>Action list run at the end, or −1.</summary>
        public int EndActions { get; }
    }
}
