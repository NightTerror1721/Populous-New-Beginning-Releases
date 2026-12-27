using UnityEngine;
using EntityId = Populous.Core.Identity.EntityId;

namespace Populous.UI.Hud.Ports
{
    /// <summary>
    /// Where a thing's info popup hangs on screen (plan F13.6): a building's roof (its chimney point), a model's middle, a
    /// person's or sprite's top. The composition root implements it over the world's views; the HUD never reads them.
    /// </summary>
    public interface IThingAnchorPort
    {
        /// <summary>
        /// The anchor of <paramref name="target"/> in screen pixels (y up); false when it is not drawn.
        /// <paramref name="hidden"/>: the anchor is behind the drawn ground (beyond the planet's horizon or behind a hill), so
        /// its popup must not show through it.
        /// </summary>
        bool TryAnchor(EntityId target, out Vector2 screen, out bool hidden);
    }
}
