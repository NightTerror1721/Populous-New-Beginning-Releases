using System;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Spatial;

namespace Populous.Simulation.Entities
{
    /// <summary>The accessor of effect entities.</summary>
    public readonly struct EffectFields : IEntityFieldHasher<EffectData>, IEntityAccess<EffectData>
    {
        /// <inheritdoc />
        public void Append(ref StateHasher hasher, in EffectData data)
        {
            EffectData copy = data;
            copy.AppendTo(ref hasher);
        }

        /// <inheritdoc />
        public ref EntityTransform TransformOf(ref EffectData data) => ref data.Transform;

        /// <inheritdoc />
        public TribeId OwnerOf(in EffectData data) => data.Owner;

        /// <inheritdoc />
        public bool IsIndexed(in EffectData data) => true;
    }
}
