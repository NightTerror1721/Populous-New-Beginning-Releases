using System;
using Populous.Core.Identity;
using Populous.Presentation.Entities;
using Populous.Presentation.Selection;
using UnityEngine;
using EntityId = Populous.Core.Identity.EntityId;

namespace Populous.Presentation.Models
{
    /// <summary>
    /// Finds the building or scenery under the pointer (plan F6.7: the hover outline): of the model views drawn this frame
    /// whose rectangle holds the pointer, those whose triangles (bent and projected as drawn) hold it are hits; the nearest
    /// to the eye wins (ties: the lower slot). Buildings and scenery are tried together. No allocation.
    /// </summary>
    public sealed class ModelPicker
    {
        private readonly EntityViewRegistry _views;

        /// <summary>A picker over the model views of <paramref name="views"/>.</summary>
        public ModelPicker(EntityViewRegistry views)
        {
            _views = views ?? throw new ArgumentNullException(nameof(views));
        }

        /// <summary>The model view of <paramref name="id"/> (a rider's vehicle under the pointer), or null.</summary>
        public ModelView ViewOf(EntityId id) => _views.ViewOf(id) as ModelView;

        /// <summary>
        /// The farthest depth (along the camera's forward axis) a hit may have: the terrain's depth under the pointer plus a
        /// margin, set each frame by the caller (<see cref="PointerOcclusion"/>); infinity = no terrain under the pointer.
        /// </summary>
        public float MaxDepth { get; set; } = float.PositiveInfinity;

        /// <summary>The depth of the last pick's hit (along the camera's forward axis); infinity when it found nothing.</summary>
        public float LastDepth { get; private set; } = float.PositiveInfinity;

        /// <summary>Whether scenery is picked as well as buildings (the style's choice).</summary>
        public bool IncludeScenery { get; set; } = true;

        /// <summary>The model view under <paramref name="pointer"/> (pixels, origin bottom left), or null.</summary>
        public ModelView Pick(in ScreenProjector projector, Vector2 pointer)
        {
            if (_views.World == null)
            {
                LastDepth = float.PositiveInfinity;
                return null;
            }

            ModelView best = null;
            float bestDepth = float.MaxValue;
            Pick(EntityKind.Building, projector, pointer, ref best, ref bestDepth);
            if (IncludeScenery)
            {
                Pick(EntityKind.Scenery, projector, pointer, ref best, ref bestDepth);
            }

            LastDepth = best != null ? bestDepth : float.PositiveInfinity;
            return best;
        }

        /// <summary>The scenery model under <paramref name="pointer"/> whatever <see cref="IncludeScenery"/> says (orders on trees), or null.</summary>
        public ModelView PickScenery(in ScreenProjector projector, Vector2 pointer)
        {
            if (_views.World == null)
            {
                LastDepth = float.PositiveInfinity;
                return null;
            }

            ModelView best = null;
            float bestDepth = float.MaxValue;
            Pick(EntityKind.Scenery, projector, pointer, ref best, ref bestDepth);
            LastDepth = best != null ? bestDepth : float.PositiveInfinity;
            return best;
        }

        /// <summary>The vehicle model under <paramref name="pointer"/> (a board order, plan F12.1.3), or null.</summary>
        public ModelView PickVehicle(in ScreenProjector projector, Vector2 pointer)
        {
            if (_views.World == null)
            {
                LastDepth = float.PositiveInfinity;
                return null;
            }

            ModelView best = null;
            float bestDepth = float.MaxValue;
            Pick(EntityKind.Vehicle, projector, pointer, ref best, ref bestDepth);
            LastDepth = best != null ? bestDepth : float.PositiveInfinity;
            return best;
        }

        // Scenery the pointer ignores (the reincarnation site's pillars: role "unpickable").
        private bool IsUnpickable(ModelView view)
        {
            Populous.Simulation.IWorldView world = _views.World;
            return view.Kind == EntityKind.Scenery && world.Entities.Scenery.TryRead(view.Id, out int slot)
                && (world.Definitions.Scenery(world.Entities.Scenery.Read(slot).Definition).Roles & Populous.Data.Definitions.SceneryRoles.Unpickable) != 0;
        }

        private void Pick(EntityKind kind, in ScreenProjector projector, Vector2 pointer, ref ModelView best, ref float bestDepth)
        {
            int count = _views.ActiveViewsOf(kind);
            for (int i = 0; i < count; i++)
            {
                if (!(_views.ActiveView(kind, i) is ModelView view) || view.Id.IsNone || !view.IsDrawn || IsUnpickable(view))
                {
                    continue;
                }

                // A model the terrain hides there (behind a hill, past the planet's curve) is not under the pointer.
                if (!view.HitTest(projector, pointer, out float depth) || depth > MaxDepth)
                {
                    continue;
                }

                EntityId id = view.Id;
                if (best == null || depth < bestDepth || (depth == bestDepth && id.Index < best.Id.Index))
                {
                    best = view;
                    bestDepth = depth;
                }
            }
        }
    }
}
