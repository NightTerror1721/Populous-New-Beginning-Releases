using System;

namespace Populous.Data.Definitions
{
    /// <summary>Avoidance and group numbers (plan F7.14, D29–D31), durations in turns.</summary>
    public sealed class AvoidanceRules : IEquatable<AvoidanceRules>
    {
        /// <summary>The rules.</summary>
        /// <exception cref="ArgumentException">A negative value.</exception>
        public AvoidanceRules(bool enabled, int lookAheadTurns, int vesselWaitTurns, int bounceTurns, int maxGroupMembers, int rowColumns,
            int rowSpacing, int tooFarOut)
        {
            Enabled = enabled;
            LookAheadTurns = DefinitionId.NotNegative(lookAheadTurns, "avoidance", "lookAheadTurns");
            VesselWaitTurns = DefinitionId.NotNegative(vesselWaitTurns, "avoidance", "vesselWaitTurns");
            BounceTurns = DefinitionId.NotNegative(bounceTurns, "avoidance", "bounceTurns");
            if (maxGroupMembers < 1 || rowColumns < 1)
            {
                throw new ArgumentException("avoidance: maxGroupMembers and rowColumns must be at least 1");
            }

            MaxGroupMembers = maxGroupMembers;
            RowColumns = rowColumns;
            RowSpacing = DefinitionId.NotNegative(rowSpacing, "avoidance", "rowSpacing");
            TooFarOut = DefinitionId.NotNegative(tooFarOut, "avoidance", "tooFarOut");
        }

        /// <summary>The original's values: 12 per group in rows of 3, 288 apart; vessels wait 12 turns; flyers bounce 9.</summary>
        public static AvoidanceRules Original { get; } = new AvoidanceRules(true, 3, 12, 9, 12, 3, 288, 2048);

        /// <summary>Whether movers avoid each other.</summary>
        public bool Enabled { get; }

        /// <summary>Turns ahead a walker looks for a collision.</summary>
        public int LookAheadTurns { get; }

        /// <summary>Turns a blocked vessel waits before it plans again.</summary>
        public int VesselWaitTurns { get; }

        /// <summary>Turns a flyer flies away after meeting another.</summary>
        public int BounceTurns { get; }

        /// <summary>Members per group; larger orders make several groups.</summary>
        public int MaxGroupMembers { get; }

        /// <summary>Places per row of a group.</summary>
        public int RowColumns { get; }

        /// <summary>Distance between places (world units).</summary>
        public int RowSpacing { get; }

        /// <summary>Distance behind its place at which a member leaves its group.</summary>
        public int TooFarOut { get; }

        /// <inheritdoc />
        public bool Equals(AvoidanceRules other) => other != null && Enabled == other.Enabled && LookAheadTurns == other.LookAheadTurns
            && VesselWaitTurns == other.VesselWaitTurns && BounceTurns == other.BounceTurns && MaxGroupMembers == other.MaxGroupMembers
            && RowColumns == other.RowColumns && RowSpacing == other.RowSpacing && TooFarOut == other.TooFarOut;

        /// <inheritdoc />
        public override bool Equals(object obj) => Equals(obj as AvoidanceRules);

        /// <inheritdoc />
        public override int GetHashCode() => LookAheadTurns ^ (BounceTurns << 4);
    }
}
