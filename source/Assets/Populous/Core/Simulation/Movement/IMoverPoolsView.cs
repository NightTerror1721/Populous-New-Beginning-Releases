using Populous.Core.Identity;

namespace Populous.Simulation.Movement
{
    /// <summary>Every pool of movers, read only (what presentation and the console see of <see cref="MoverPools"/>).</summary>
    public interface IMoverPoolsView
    {
        /// <inheritdoc cref="MoverPools.Count"/>
        int Count { get; }

        /// <summary>Pool by order (0 units, 1 vehicles).</summary>
        IMoverPoolView this[int index] { get; }

        /// <summary>The pool and slot of a live mover (a unit inside a building is none).</summary>
        bool TryGet(EntityId id, out IMoverPoolView pool, out int slot);
    }
}
