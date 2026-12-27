using System;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// One navigation layer (plan F7, D2): a medium and a hull clearance. The original's movers need two: <c>land</c>
    /// (clearance 0, respects no-access) and <c>sea</c> (clearance 1 node, ignores no-access like the original's boats).
    /// A bigger ship class is a new layer with a larger clearance.
    /// </summary>
    public sealed class NavLayerDefinition : IEquatable<NavLayerDefinition>
    {
        /// <summary>Largest hull clearance, in nodes (the clearance map is capped at 7).</summary>
        public const int MaxClearance = 7;

        /// <summary>A layer.</summary>
        /// <exception cref="ArgumentException">An invalid id, an unknown medium or a clearance above <see cref="MaxClearance"/>.</exception>
        public NavLayerDefinition(string id, NavMedium medium, int minClearance, bool respectsNoAccess, NavSlopeCost slopeCost = null)
        {
            Id = DefinitionId.Require(id, "navigation layer");
            if (medium != NavMedium.Land && medium != NavMedium.Water)
            {
                throw new ArgumentException("navigation layer \"" + id + "\": unknown medium " + (int)medium);
            }

            if (minClearance < 0 || minClearance > MaxClearance)
            {
                throw new ArgumentException("navigation layer \"" + id + "\": minClearance " + minClearance + " is outside 0 … " + MaxClearance);
            }

            Medium = medium;
            MinClearance = (byte)minClearance;
            RespectsNoAccess = respectsNoAccess;
            SlopeCost = slopeCost;
        }

        /// <summary>"land", "sea"…</summary>
        public string Id { get; }

        /// <summary>What the layer moves on.</summary>
        public NavMedium Medium { get; }

        /// <summary>Hull size in nodes: a node is usable only this many nodes away from an unusable one.</summary>
        public byte MinClearance { get; }

        /// <summary>Whether the level's no-access cells block this layer.</summary>
        public bool RespectsNoAccess { get; }

        /// <summary>Route cost of slopes; null = every step costs its length (the original).</summary>
        public NavSlopeCost SlopeCost { get; }

        /// <inheritdoc />
        public bool Equals(NavLayerDefinition other) => other != null && Id == other.Id && Medium == other.Medium
            && MinClearance == other.MinClearance && RespectsNoAccess == other.RespectsNoAccess && Equals(SlopeCost, other.SlopeCost);

        /// <inheritdoc />
        public override bool Equals(object obj) => Equals(obj as NavLayerDefinition);

        /// <inheritdoc />
        public override int GetHashCode() => Id.GetHashCode() ^ ((int)Medium << 8) ^ (MinClearance << 16);
    }
}
