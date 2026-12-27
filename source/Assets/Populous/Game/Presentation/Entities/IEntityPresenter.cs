using Populous.Core.Identity;
using Populous.Simulation;

namespace Populous.Presentation.Entities
{
    /// <summary>
    /// The view of one entity (a person, a model…). Views are pooled: <see cref="Show"/> and <see cref="Hide"/> replace
    /// creating and destroying, so nothing is instantiated after loading.
    /// </summary>
    public interface IEntityPresenter
    {
        /// <summary>The entity shown, or <see cref="EntityId.None"/> while pooled.</summary>
        EntityId Id { get; }

        /// <summary>Starts showing an entity.</summary>
        void Show(EntityId id);

        /// <summary>Stops showing it (back to the pool).</summary>
        void Hide();

        /// <summary>Places the view from the world, once per frame after the frame's ticks.</summary>
        /// <param name="slot">The entity's slot in its pool (read the data with it, no id lookup).</param>
        /// <param name="alpha">Interpolation between the last two ticks, 0 … 1.</param>
        void Refresh(IWorldView world, int slot, float alpha, in CameraFrame camera);
    }
}
