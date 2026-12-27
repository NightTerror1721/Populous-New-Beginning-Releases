using System;
using System.Collections.Generic;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// The optional <c>ai</c> block of a unit, building, spell or vehicle definition (plan F15.3, design module
    /// <c>capabilities</c>, part AiTraits): what the computer AI needs to know about it that the rules do not say. Mods give
    /// their content an <c>ai</c> block and the AI uses it with no code; content without one is ignored by the AI (logged
    /// once). Values are mana equivalents (ME, design module <c>valuation</c>); 0 = derive from the definition.
    /// </summary>
    public sealed class AiTraits : IEquatable<AiTraits>
    {
        // Before None: static fields start in order.
        private static readonly string[] NoCounters = Array.Empty<string>();

        /// <summary>No block.</summary>
        public static readonly AiTraits None = new AiTraits();

        /// <summary>A block.</summary>
        /// <exception cref="ArgumentOutOfRangeException">A negative number or a tier above <see cref="MaxTier"/>.</exception>
        /// <exception cref="ArgumentException">An empty id in <paramref name="counters"/>.</exception>
        public AiTraits(AiRoles roles = AiRoles.None, int value = 0, int threat = 0, int rangeCells = 0, AiTargetKinds targets = AiTargetKinds.None,
            IReadOnlyList<string> counters = null, int tier = 0, AiSpellRole spellRole = AiSpellRole.None, AiDangerZone danger = default,
            AiSpellEffect effect = default, AiTerrainUses terrainUses = AiTerrainUses.None)
        {
            if (value < 0 || threat < 0 || rangeCells < 0)
            {
                throw new ArgumentOutOfRangeException(value < 0 ? nameof(value) : threat < 0 ? nameof(threat) : nameof(rangeCells), "must not be negative");
            }

            if (tier < 0 || tier > MaxTier)
            {
                throw new ArgumentOutOfRangeException(nameof(tier), tier, "must be 0-" + MaxTier);
            }

            var copy = counters == null || counters.Count == 0 ? NoCounters : new string[counters.Count];
            for (int i = 0; i < copy.Length; i++)
            {
                copy[i] = DefinitionId.Require(counters[i], "counter");
            }

            Roles = roles;
            Value = value;
            Threat = threat;
            RangeCells = rangeCells;
            Targets = targets;
            Counters = copy;
            Tier = tier;
            SpellRole = spellRole;
            Danger = danger;
            Effect = effect;
            TerrainUses = terrainUses;
        }

        /// <summary>The highest <see cref="Tier"/>.</summary>
        public const int MaxTier = 5;

        /// <summary>What it is good for.</summary>
        public AiRoles Roles { get; }

        /// <summary>What it is worth to its owner, in ME (0 = derive from costs and stats).</summary>
        public int Value { get; }

        /// <summary>The damage it can do to an enemy, in ME (0 = derive from combat stats).</summary>
        public int Threat { get; }

        /// <summary>How far it reaches, in cells (0 = melee or not applicable).</summary>
        public int RangeCells { get; }

        /// <summary>What it can hurt.</summary>
        public AiTargetKinds Targets { get; }

        /// <summary>Ids of the unit definitions it beats (Training answers the enemy mix with them).</summary>
        public IReadOnlyList<string> Counters { get; }

        /// <summary>How strong it is, 1 (weak) to 5 (decisive); 0 = not rated. Difficulty limits the tiers a tribe uses.</summary>
        public int Tier { get; }

        /// <summary>A spell's part in an attack.</summary>
        public AiSpellRole SpellRole { get; }

        /// <summary>A spell's danger to its own side.</summary>
        public AiDangerZone Danger { get; }

        /// <summary>What a spell does to its targets, as the AI estimates it (plan F15.9a); none for other content.</summary>
        public AiSpellEffect Effect { get; }

        /// <summary>What a terrain spell can do for the Terrain manager (plan F15.9b).</summary>
        public AiTerrainUses TerrainUses { get; }

        /// <summary>Whether the block says nothing (the AI ignores the content).</summary>
        public bool IsEmpty => Equals(None);

        /// <inheritdoc />
        public bool Equals(AiTraits other)
        {
            if (other == null || Roles != other.Roles || Value != other.Value || Threat != other.Threat || RangeCells != other.RangeCells
                || Targets != other.Targets || Tier != other.Tier || SpellRole != other.SpellRole || !Danger.Equals(other.Danger)
                || !Effect.Equals(other.Effect) || TerrainUses != other.TerrainUses
                || Counters.Count != other.Counters.Count)
            {
                return false;
            }

            for (int i = 0; i < Counters.Count; i++)
            {
                if (!string.Equals(Counters[i], other.Counters[i], StringComparison.Ordinal))
                {
                    return false;
                }
            }

            return true;
        }

        /// <inheritdoc />
        public override bool Equals(object obj) => Equals(obj as AiTraits);

        /// <inheritdoc />
        public override int GetHashCode() => ((int)Roles * 397) ^ Value ^ (Tier << 24);
    }
}
