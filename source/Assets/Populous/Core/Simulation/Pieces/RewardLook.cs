using System;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Simulation.Effects;

namespace Populous.Simulation.Pieces
{
    /// <summary>How a reward shows: what it gives (kind and definition), how many, and whether a site previews it by default.</summary>
    public readonly struct RewardLook
    {
        /// <summary>A look.</summary>
        public RewardLook(RewardLookKind kind, int definition, int count, bool preview)
        {
            Kind = kind;
            Definition = definition;
            Count = count;
            Preview = preview;
        }

        /// <summary>What kind of thing is given (the icon set to draw from).</summary>
        public RewardLookKind Kind { get; }

        /// <summary>Spell or building index, or −1.</summary>
        public int Definition { get; }

        /// <summary>Charges, uses or mana (0 = permanent).</summary>
        public int Count { get; }

        /// <summary>The site shows it from the start by default.</summary>
        public bool Preview { get; }
    }
}
