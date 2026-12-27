using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Input.Orders;
using UnityEngine;
using EntityId = Populous.Core.Identity.EntityId;

namespace Populous.Input.Players
{
    /// <summary>
    /// What the scene shows under the pointer, for the <see cref="PlayerController"/>: the scene picks people on screen and
    /// the ground on the bent terrain (plan F6.3, F3.12). An interface, so the controller is tested with fakes.
    /// </summary>
    public interface IPointerTargets
    {
        /// <summary>The ground point under <paramref name="screen"/> (pixels, origin bottom left); false off the terrain.</summary>
        bool TryGround(Vector2 screen, out WorldCoord ground);

        /// <summary>The person under <paramref name="screen"/>, else the ground there, else nothing.</summary>
        PointerTarget TargetAt(Vector2 screen);

        /// <summary>
        /// The visible own followers of <paramref name="unit"/>'s type, in slot order, into <paramref name="into"/> (plan
        /// D22). Returns how many were written.
        /// </summary>
        int CollectSameType(EntityId unit, EntityId[] into);
    }
}
