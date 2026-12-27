using System;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Simulation.Effects;

namespace Populous.Simulation.Pieces
{
    /// <summary>
    /// What a running piece sees (plan F10.1): the services, the effect it belongs to (none for trigger and status actions), its
    /// compiled arguments, its state words, the tribe it acts for and the effect's points. Passed by <c>ref</c>: a piece may draw
    /// from <see cref="Rng"/> and the runner keeps the new state.
    /// </summary>
    public ref struct PieceContext
    {
        /// <summary>Simulation services.</summary>
        public EffectServices Services;

        /// <summary>The effect running the piece, or none.</summary>
        public EntityId Effect;

        /// <summary>The piece's arguments, one int per parameter.</summary>
        public ReadOnlySpan<int> Args;

        /// <summary>The piece's state words for this instance.</summary>
        public Span<int> State;

        /// <summary>The tribe the piece acts for: the owner, or the beneficiary when the argument <c>tribe</c> says so.</summary>
        public TribeId Tribe;

        /// <summary>The effect's owner.</summary>
        public TribeId Owner;

        /// <summary>The tribe a phase condition chose (or the owner).</summary>
        public TribeId Beneficiary;

        /// <summary>Where the effect stands now.</summary>
        public WorldCoord Position;

        /// <summary>Its target point.</summary>
        public WorldCoord Target;

        /// <summary>Its origin (the caster's side for directional spells).</summary>
        public WorldCoord Origin;

        /// <summary>Its target entity, or none.</summary>
        public EntityId TargetEntity;

        /// <summary>What created it (the caster, a trigger's site…), or none.</summary>
        public EntityId Source;

        /// <summary>Turns since the current phase started.</summary>
        public int PhaseAge;

        /// <summary>Turns since the effect started.</summary>
        public int Age;

        /// <summary>Hits of this step so far.</summary>
        public int Hits;

        /// <summary>The instance's random state (deterministic, per effect).</summary>
        public uint Rng;

        /// <summary>The level trigger running the piece: its index + 1 (0 = none).</summary>
        public int TriggerPlusOne;

        /// <summary>Argument <paramref name="index"/>.</summary>
        public int Arg(int index) => Args[index];

        /// <summary>A number in 0 … <paramref name="maxExclusive"/> − 1 from the instance's stream.</summary>
        public int NextInt(int maxExclusive)
        {
            Rng = EffectRandom.Next(Rng);
            return maxExclusive <= 0 ? 0 : (int)((ulong)Rng * (uint)maxExclusive >> 32);
        }

        /// <summary>A number in <paramref name="min"/> … <paramref name="max"/> (both included).</summary>
        public int NextRange(int min, int max) => max <= min ? min : min + NextInt(max - min + 1);
    }
}
