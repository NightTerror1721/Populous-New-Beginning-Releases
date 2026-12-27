using Populous.Core.Identity;

namespace Populous.Simulation.Entities
{
    /// <summary>
    /// Gives generic code (spatial queries, the registry) the shared parts of one entity struct: its
    /// <see cref="EntityTransform"/> and its owner. Implemented by the same small struct per data type as
    /// <see cref="IEntityFieldHasher{T}"/> (<see cref="UnitFields"/>…), used through a generic constraint (no boxing).
    /// A struct cannot hand out a reference to its own field, which is why this is a separate accessor and not a
    /// property of the data struct.
    /// </summary>
    public interface IEntityAccess<T> where T : struct
    {
        /// <summary>The transform stored in <paramref name="data"/>.</summary>
        ref EntityTransform TransformOf(ref T data);

        /// <summary>The owner stored in <paramref name="data"/>.</summary>
        TribeId OwnerOf(in T data);

        /// <summary>Whether the entity is listed in its spatial index (false for a unit inside a building, plan F9.9 D13).</summary>
        bool IsIndexed(in T data);
    }
}
