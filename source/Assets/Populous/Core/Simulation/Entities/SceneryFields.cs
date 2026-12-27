using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Mathematics;

namespace Populous.Simulation.Entities
{
    /// <summary>Hashes and reads the transform of <see cref="SceneryData"/>.</summary>
    public readonly struct SceneryFields : IEntityFieldHasher<SceneryData>, IEntityAccess<SceneryData>
    {
        /// <inheritdoc />
        public void Append(ref StateHasher hasher, in SceneryData data)
        {
            EntityTransform transform = data.Transform;
            transform.AppendTo(ref hasher);
            hasher.Add((uint)data.Definition.Value);
            hasher.Add((uint)data.Owner.Raw);
            hasher.Add(data.Variant);
            hasher.Add(data.Wood);
            hasher.Add(data.Growth);
            hasher.Add(data.Reserved);
            hasher.Add(data.Age);
            hasher.Add(data.Break | ((data.BreakStage & 0xff) << 8) | (IntMath.Bit(data.Sinking) << 16));
            hasher.Add((uint)(ushort)data.Pitch | ((uint)(ushort)data.Roll << 16));
        }

        /// <inheritdoc />
        public ref EntityTransform TransformOf(ref SceneryData data) => ref data.Transform;

        /// <inheritdoc />
        public TribeId OwnerOf(in SceneryData data) => data.Owner;

        /// <inheritdoc />
        public bool IsIndexed(in SceneryData data) => true;
    }
}
