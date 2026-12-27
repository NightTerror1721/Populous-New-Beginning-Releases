using Populous.Core.Hashing;

namespace Populous.Simulation.Entities
{
    /// <summary>
    /// Adds the fields of one entity struct to a state hash, field by field in a fixed order. Implemented by a small
    /// struct per data type (<see cref="UnitFields"/>…) and used through a generic constraint, so there is no boxing.
    /// </summary>
    public interface IEntityFieldHasher<T> where T : struct
    {
        /// <summary>Adds every gameplay field of <paramref name="data"/>.</summary>
        void Append(ref StateHasher hasher, in T data);
    }
}
