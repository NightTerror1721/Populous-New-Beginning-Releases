using System;

namespace Populous.Data.Definitions
{
    /// <summary>Vehicle arrival and idle rules (plan F7, D27, D28), original values, per game turn.</summary>
    public sealed class VehicleMotionRules : IEquatable<VehicleMotionRules>
    {
        /// <summary>The values.</summary>
        /// <exception cref="ArgumentException">A negative value.</exception>
        public VehicleMotionRules(int settleSpeed, int alignEveryTurns, int alignRate, int idleCheckTurns, int driftSpeed, int driftRange, int driftRetargetTurns, int driftRetargetFoundTurns, int driftReachUnits, int strandTiltRate, int standCheckTurns)
        {
            SettleSpeed = DefinitionId.NotNegative(settleSpeed, "vehicleMotion", "settleSpeed");
            AlignEveryTurns = DefinitionId.NotNegative(alignEveryTurns, "vehicleMotion", "alignEveryTurns");
            AlignRate = DefinitionId.NotNegative(alignRate, "vehicleMotion", "alignRate");
            IdleCheckTurns = DefinitionId.NotNegative(idleCheckTurns, "vehicleMotion", "idleCheckTurns");
            DriftSpeed = DefinitionId.NotNegative(driftSpeed, "vehicleMotion", "driftSpeed");
            DriftRange = DefinitionId.NotNegative(driftRange, "vehicleMotion", "driftRange");
            DriftRetargetTurns = DefinitionId.NotNegative(driftRetargetTurns, "vehicleMotion", "driftRetargetTurns");
            DriftRetargetFoundTurns = DefinitionId.NotNegative(driftRetargetFoundTurns, "vehicleMotion", "driftRetargetFoundTurns");
            DriftReachUnits = DefinitionId.NotNegative(driftReachUnits, "vehicleMotion", "driftReachUnits");
            StrandTiltRate = DefinitionId.NotNegative(strandTiltRate, "vehicleMotion", "strandTiltRate");
            StandCheckTurns = DefinitionId.NotNegative(standCheckTurns, "vehicleMotion", "standCheckTurns");
        }

        /// <summary>The original's values.</summary>
        public static VehicleMotionRules Original { get; } = new VehicleMotionRules(12, 32, 11, 64, 8, 4096, 64, 128, 79, 8, 20);

        /// <summary>Settle slide speed, units per turn (12).</summary>
        public int SettleSpeed { get; }

        /// <summary>Turns between shore alignments (32).</summary>
        public int AlignEveryTurns { get; }

        /// <summary>Alignment turn, steps per turn (11).</summary>
        public int AlignRate { get; }

        /// <summary>Turns between idle checks (64).</summary>
        public int IdleCheckTurns { get; }

        /// <summary>Drift speed, units per turn (8).</summary>
        public int DriftSpeed { get; }

        /// <summary>Distance of a random drift target (4,096).</summary>
        public int DriftRange { get; }

        /// <summary>Turns before a drift picks a new target (64).</summary>
        public int DriftRetargetTurns { get; }

        /// <summary>The same once a shore spot was found (128).</summary>
        public int DriftRetargetFoundTurns { get; }

        /// <summary>Distance at which a drift ends (79).</summary>
        public int DriftReachUnits { get; }

        /// <summary>Tilt of a stranded vessel per turn (8).</summary>
        public int StrandTiltRate { get; }

        /// <summary>Turns between stand checks (20).</summary>
        public int StandCheckTurns { get; }

        /// <inheritdoc />
        public bool Equals(VehicleMotionRules other) => other != null && SettleSpeed == other.SettleSpeed && AlignEveryTurns == other.AlignEveryTurns && AlignRate == other.AlignRate && IdleCheckTurns == other.IdleCheckTurns && DriftSpeed == other.DriftSpeed && DriftRange == other.DriftRange && DriftRetargetTurns == other.DriftRetargetTurns && DriftRetargetFoundTurns == other.DriftRetargetFoundTurns && DriftReachUnits == other.DriftReachUnits && StrandTiltRate == other.StrandTiltRate && StandCheckTurns == other.StandCheckTurns;

        /// <inheritdoc />
        public override bool Equals(object obj) => Equals(obj as VehicleMotionRules);

        /// <inheritdoc />
        public override int GetHashCode() => SettleSpeed ^ (AlignEveryTurns << 8);
    }
}
