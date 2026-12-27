using System;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Simulation.Effects;

namespace Populous.Simulation.Pieces
{
    /// <summary>
    /// What a condition piece sees: its arguments, state and the per-tribe progress words it may use, the place it watches
    /// (trigger or effect position and cell radius) and the owner. It sets <see cref="Met"/> and <see cref="MetTribe"/>.
    /// </summary>
    public ref struct ConditionContext
    {
        /// <summary>Simulation services.</summary>
        public EffectServices Services;

        /// <summary>The condition's arguments.</summary>
        public ReadOnlySpan<int> Args;

        /// <summary>The condition's state words.</summary>
        public Span<int> State;

        /// <summary>Progress per tribe (index = tribe raw, 0 = neutral), kept between checks.</summary>
        public Span<int> Progress;

        /// <summary>Where it is watched.</summary>
        public WorldCoord Position;

        /// <summary>Altitude of what is watched (an effect's; 0 for a trigger), height units.</summary>
        public int Altitude;

        /// <summary>Cells around <see cref="Position"/> that count (0 = the cell itself).</summary>
        public int CellRadius;

        /// <summary>Owner of the trigger or effect.</summary>
        public TribeId Owner;

        /// <summary>Entity the condition is about (the worship site…), or none.</summary>
        public EntityId Subject;

        /// <summary>Turns since the condition started watching (since the trigger or phase became active).</summary>
        public int Checks;

        /// <summary>The current turn.</summary>
        public long Turn;

        /// <summary>Worship added to the need by the trigger's growth gate.</summary>
        public int Extra;

        /// <summary>The level trigger evaluating: its index + 1 (0 = none).</summary>
        public int TriggerPlusOne;

        /// <summary>Set by the piece: the condition holds now.</summary>
        public bool Met;

        /// <summary>Set by the piece: the tribe that met it (neutral = the owner).</summary>
        public TribeId MetTribe;

        /// <summary>Argument <paramref name="index"/>.</summary>
        public int Arg(int index) => Args[index];
    }
}
