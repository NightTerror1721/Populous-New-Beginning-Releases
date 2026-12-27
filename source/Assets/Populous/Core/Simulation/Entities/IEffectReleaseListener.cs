using System;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Spatial;

namespace Populous.Simulation.Entities
{
    /// <summary>Hears about effects about to be released (the effect system frees their arena blocks).</summary>
    public interface IEffectReleaseListener
    {
        /// <summary>The effect is released after this call.</summary>
        void OnEffectReleasing(EntityId id, ref EffectData effect);
    }
}
