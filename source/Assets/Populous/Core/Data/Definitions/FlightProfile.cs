using System;

namespace Populous.Data.Definitions
{
    /// <summary>Flight height (plan F7, D15): cruise = ground + offset, the highest of LookAheadSamples points ahead, reached at the climb and descent rates. Values in the original's units, per game turn.</summary>
    public sealed class FlightProfile : IEquatable<FlightProfile>
    {
        /// <summary>The values.</summary>
        /// <exception cref="ArgumentException">A negative value.</exception>
        public FlightProfile(int cruiseHeight, int cruiseHeightOverStructures, int climbRate, int descentRate, int lookAheadSamples, int lookAheadStepPercent)
        {
            CruiseHeight = DefinitionId.NotNegative(cruiseHeight, "FlightProfile", "cruiseHeight");
            CruiseHeightOverStructures = DefinitionId.NotNegative(cruiseHeightOverStructures, "FlightProfile", "cruiseHeightOverStructures");
            ClimbRate = DefinitionId.NotNegative(climbRate, "FlightProfile", "climbRate");
            DescentRate = DefinitionId.NotNegative(descentRate, "FlightProfile", "descentRate");
            LookAheadSamples = DefinitionId.NotNegative(lookAheadSamples, "FlightProfile", "lookAheadSamples");
            LookAheadStepPercent = DefinitionId.NotNegative(lookAheadStepPercent, "FlightProfile", "lookAheadStepPercent");
        }

        /// <summary>Height above the ground.</summary>
        public int CruiseHeight { get; }

        /// <summary>Height above building cells (f9).</summary>
        public int CruiseHeightOverStructures { get; }

        /// <summary>Units per turn up.</summary>
        public int ClimbRate { get; }

        /// <summary>Units per turn down.</summary>
        public int DescentRate { get; }

        /// <summary>Points ahead sampled (3).</summary>
        public int LookAheadSamples { get; }

        /// <summary>Spacing of the samples in percent of the per-turn speed (200).</summary>
        public int LookAheadStepPercent { get; }

        /// <inheritdoc />
        public bool Equals(FlightProfile other) => other != null && CruiseHeight == other.CruiseHeight && CruiseHeightOverStructures == other.CruiseHeightOverStructures && ClimbRate == other.ClimbRate && DescentRate == other.DescentRate && LookAheadSamples == other.LookAheadSamples && LookAheadStepPercent == other.LookAheadStepPercent;

        /// <inheritdoc />
        public override bool Equals(object obj) => Equals(obj as FlightProfile);

        /// <inheritdoc />
        public override int GetHashCode() => CruiseHeight ^ (CruiseHeightOverStructures << 8);
    }
}
