using Populous.Core.Identity;
using Populous.Presentation.Entities;
using Populous.Presentation.Models;
using Populous.Presentation.Selection;
using Populous.UI.Hud.Ports;
using UnityEngine;
using EntityId = Populous.Core.Identity.EntityId;

namespace Populous.App.Matches
{
    /// <summary>
    /// Where info popups hang (plan F13.6, the F9.16 rule): a building's roof (its chimney point, where the 1.5's stalk points),
    /// its top or, for a plan, its anchor cell; a model's middle; a person's or sprite's top. Over the world's views and the
    /// camera of this frame (<see cref="Use"/>).
    /// </summary>
    public sealed class ThingAnchorPort : IThingAnchorPort
    {
        private EntityViewRegistry _views;
        private ScreenProjector _projector;
        private IGroundDepth _ground;

        /// <summary>
        /// The views, the camera's projection of this frame and the drawn ground's depth (null: nothing is hidden), which hides
        /// an anchor the ground covers.
        /// </summary>
        public void Use(EntityViewRegistry views, in ScreenProjector projector, IGroundDepth ground = null)
        {
            _views = views;
            _projector = projector;
            _ground = ground;
        }

        /// <inheritdoc/>
        public bool TryAnchor(EntityId target, out Vector2 screen, out bool hidden)
        {
            screen = default;
            hidden = false;
            if (_views == null)
            {
                return false;
            }

            float depth;
            if (target.Kind == EntityKind.Building && _views.ViewOf(target) is ModelView building
                && (building.TryGetInfoAnchor(out Vector3 roof) || building.TryGetTop(out roof) || building.TryGetPlanAnchor(out roof))
                && _projector.TryProject(roof, out screen, out depth))
            {
                hidden = Covered(_ground, screen, depth);
                return true;
            }

            if (!(_views.ViewOf(target) is IScreenPickable pickable) || !pickable.TryGetScreenRect(_projector, out ScreenRect rect))
            {
                return false;
            }

            bool top = !(pickable is ModelView model) || model.IsDrawnSprite;
            float y = top ? rect.YMax : (rect.YMin + rect.YMax) * 0.5f;
            screen = new Vector2((rect.XMin + rect.XMax) * 0.5f, y);
            hidden = Covered(_ground, screen, rect.Depth) && !IsTopInSight(pickable as ModelView);
            return true;
        }

        // A hill over the middle of a stone head does not hide its popup while the head's top still shows.
        private bool IsTopInSight(ModelView model) =>
            model != null && model.TryGetTop(out Vector3 top) && _projector.TryProject(top, out Vector2 screen, out float depth)
            && !Covered(_ground, screen, depth);

        /// <summary>
        /// True when the drawn ground at <paramref name="screen"/> is nearer than <paramref name="depth"/> by more than the
        /// pointer's margin (<see cref="PointerOcclusion.Hides"/>): the anchor is beyond the horizon or behind a hill.
        /// </summary>
        public static bool Covered(IGroundDepth ground, Vector2 screen, float depth) =>
            ground != null && ground.TryGroundDepth(screen, out float groundDepth) && PointerOcclusion.Hides(groundDepth, depth);
    }
}
