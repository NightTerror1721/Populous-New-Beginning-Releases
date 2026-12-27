using Populous.Core.Identity;

namespace Populous.Simulation.Entities
{
    /// <summary>Told of every unit or vehicle about to be released, so its route and request are dropped (plan F7.7).</summary>
    public interface IMoverReleaseListener
    {
        /// <summary><paramref name="id"/> is about to be released; <paramref name="movement"/> is its movement state.</summary>
        void OnMoverReleasing(EntityId id, ref Populous.Simulation.Movement.MoverState movement);
    }
}