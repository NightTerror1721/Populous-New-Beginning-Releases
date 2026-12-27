using System;

namespace Populous.Data.Definitions
{
    /// <summary>Pushes (plan F7, D25): external velocity caps, linear frictions per medium (per turn), the spin a hit gives and how it decays, and the balloon roll. Values in the original's units, per game turn.</summary>
    public sealed class PushProfile : IEquatable<PushProfile>
    {
        /// <summary>The values.</summary>
        /// <exception cref="ArgumentException">A negative value.</exception>
        public PushProfile(int maxAcross, int maxVertical, int waterFriction, int landFriction, int airFriction, int spinScale, int spinRandom, int spinDecay, int landSpinDecay, int rollDivisor, int rollCap, int rollMinSpin,
            int gravity = DefaultGravity)
        {
            MaxAcross = DefinitionId.NotNegative(maxAcross, "PushProfile", "maxAcross");
            MaxVertical = DefinitionId.NotNegative(maxVertical, "PushProfile", "maxVertical");
            WaterFriction = DefinitionId.NotNegative(waterFriction, "PushProfile", "waterFriction");
            LandFriction = DefinitionId.NotNegative(landFriction, "PushProfile", "landFriction");
            AirFriction = DefinitionId.NotNegative(airFriction, "PushProfile", "airFriction");
            SpinScale = DefinitionId.NotNegative(spinScale, "PushProfile", "spinScale");
            SpinRandom = DefinitionId.NotNegative(spinRandom, "PushProfile", "spinRandom");
            SpinDecay = DefinitionId.NotNegative(spinDecay, "PushProfile", "spinDecay");
            LandSpinDecay = DefinitionId.NotNegative(landSpinDecay, "PushProfile", "landSpinDecay");
            RollDivisor = DefinitionId.NotNegative(rollDivisor, "PushProfile", "rollDivisor");
            RollCap = DefinitionId.NotNegative(rollCap, "PushProfile", "rollCap");
            RollMinSpin = DefinitionId.NotNegative(rollMinSpin, "PushProfile", "rollMinSpin");
            Gravity = DefinitionId.NotNegative(gravity, "PushProfile", "gravity");
        }

        /// <summary>Largest horizontal push speed.</summary>
        public int MaxAcross { get; }

        /// <summary>Largest vertical push speed.</summary>
        public int MaxVertical { get; }

        /// <summary>Friction on water.</summary>
        public int WaterFriction { get; }

        /// <summary>Friction on land.</summary>
        public int LandFriction { get; }

        /// <summary>Friction in the air.</summary>
        public int AirFriction { get; }

        /// <summary>Spin per unit of push (341).</summary>
        public int SpinScale { get; }

        /// <summary>Random spin added (170).</summary>
        public int SpinRandom { get; }

        /// <summary>Spin kept per turn, /32 (28).</summary>
        public int SpinDecay { get; }

        /// <summary>Extra spin kept per turn on land, /32 (16).</summary>
        public int LandSpinDecay { get; }

        /// <summary>Roll = spin / this; 0 = no roll.</summary>
        public int RollDivisor { get; }

        /// <summary>Largest roll.</summary>
        public int RollCap { get; }

        /// <summary>Least spin that rolls.</summary>
        public int RollMinSpin { get; }

        /// <summary>The gravity of a push's height for movers that are not people (<c>gravity</c>, optional; people use <c>behaviour.launch</c>).</summary>
        public const int DefaultGravity = 32;

        /// <summary>Height units a turn taken off a vertical push of a vehicle (vessels, balloons; 32 by default).</summary>
        public int Gravity { get; }

        /// <inheritdoc />
        public bool Equals(PushProfile other) => other != null && MaxAcross == other.MaxAcross && MaxVertical == other.MaxVertical && WaterFriction == other.WaterFriction && LandFriction == other.LandFriction && AirFriction == other.AirFriction && SpinScale == other.SpinScale && SpinRandom == other.SpinRandom && SpinDecay == other.SpinDecay && LandSpinDecay == other.LandSpinDecay && RollDivisor == other.RollDivisor && RollCap == other.RollCap && RollMinSpin == other.RollMinSpin && Gravity == other.Gravity;

        /// <inheritdoc />
        public override bool Equals(object obj) => Equals(obj as PushProfile);

        /// <inheritdoc />
        public override int GetHashCode() => MaxAcross ^ (MaxVertical << 8);
    }
}
