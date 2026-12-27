using Populous.Core.Identity;
using Populous.Core.Spatial;

namespace Populous.Simulation.Effects
{
    /// <summary>What a spawn needs besides the definition: owner, points, entities, parameters and beneficiary.</summary>
    public struct EffectSpawn
    {
        /// <summary>Owner.</summary>
        public TribeId Owner;

        /// <summary>Target point.</summary>
        public WorldCoord Target;

        /// <summary>Origin (the target when not set).</summary>
        public WorldCoord? Origin;

        /// <summary>Target entity.</summary>
        public EntityId TargetEntity;

        /// <summary>Creator.</summary>
        public EntityId Source;

        /// <summary>Beneficiary (the owner when neutral).</summary>
        public TribeId Beneficiary;

        /// <summary>Height above the ground it starts at (its cues are drawn that much higher).</summary>
        public int Height;

        /// <summary>It stays at <see cref="Target"/> and <see cref="Height"/> even when its anchor follows the target entity.</summary>
        public bool Stays;
    }
}
