using System;
using Populous.Core.Identity;
using Populous.Presentation.Entities;
using Populous.Simulation;
using Populous.Simulation.Entities;
using UnityEngine;
using EntityId = Populous.Core.Identity.EntityId;

namespace Populous.Presentation.Selection
{
    /// <summary>
    /// Finds the person under the pointer: every person view drawn this frame gives its sprite's rectangle on screen; of those
    /// containing the pointer, the nearest to the eye wins, as the original's last-drawn sprite does (ties: the lower slot).
    /// Picking belongs to the view: it depends on the camera and on what is drawn. Run once per frame after the views are
    /// placed. No allocation.
    /// </summary>
    public sealed class PeoplePicker
    {
        private readonly EntityViewRegistry _views;

        public PeoplePicker(EntityViewRegistry views)
        {
            _views = views ?? throw new ArgumentNullException(nameof(views));
        }

        /// <summary>The person under <paramref name="pointer"/> (pixels, origin bottom left), or nothing.</summary>
        public PickResult Pick(in ScreenProjector projector, Vector2 pointer) => Pick(projector, pointer, float.PositiveInfinity);

        /// <summary>
        /// The person under <paramref name="pointer"/> no deeper than <paramref name="maxDepth"/> (the terrain under the pointer
        /// plus a margin, <see cref="PointerOcclusion"/>: the ground hides the rest), or nothing.
        /// </summary>
        public PickResult Pick(in ScreenProjector projector, Vector2 pointer, float maxDepth)
        {
            IWorldView world = _views.World;
            if (world == null)
            {
                return PickResult.Nothing;
            }

            int count = _views.ActiveViewsOf(EntityKind.Unit);
            bool found = false;
            EntityId best = EntityId.None;
            TribeId bestOwner = TribeId.Neutral;
            ScreenRect bestRect = default;
            for (int i = 0; i < count; i++)
            {
                IEntityPresenter view = _views.ActiveView(EntityKind.Unit, i);
                if (!(view is IScreenPickable pickable) || !pickable.TryGetScreenRect(projector, out ScreenRect rect) || !rect.Contains(pointer)
                    || rect.Depth > maxDepth)
                {
                    continue;
                }

                EntityId id = view.Id;
                // A view not yet rebound after its unit died (and its slot was reused) names nothing alive: skip it. People
                // inside a building (a tower's guard on the roof) are picked only through the building's popup. Riders are
                // picked (F12.1.3). Corpses and souls (the soul deaths) are never pointed at: the original's soul (internal 12)
                // has no pickable draw bit; bodies still in a person state (electrocuted 44, drowning 2, the swamp's 27) keep
                // it.
                if ((!found || rect.Depth < bestRect.Depth || (rect.Depth == bestRect.Depth && id.Index < best.Index))
                    && world.Entities.Units.TryRead(id, out int slot) && !world.Entities.Units.Read(slot).InBuilding
                    && !world.Definitions.Content.IsSoul(in world.Entities.Units.Read(slot))
                    && !Populous.Simulation.Behaviours.Activities.MoveSiteActivity.IsMaking(in world.Entities.Units.Read(slot)))
                {
                    found = true;
                    bestOwner = world.Entities.Units.Read(slot).Owner;
                    best = id;
                    bestRect = rect;
                }
            }

            return found ? new PickResult(best, bestOwner, bestRect) : PickResult.Nothing;
        }

        /// <summary>
        /// The people of <paramref name="tribe"/> and unit definition <paramref name="definition"/> drawn on screen this
        /// frame, in slot order, into <paramref name="into"/> (plan D22: a double-click). Returns how many were written.
        /// With <paramref name="ground"/>, people the terrain covers (behind a hill, past the planet's curve) are left out: the
        /// ground is looked for through a point a quarter up their sprite.
        /// </summary>
        public int CollectVisible(in ScreenProjector projector, TribeId tribe, DefinitionIndex definition, Span<EntityId> into,
            IGroundDepth ground = null)
        {
            IWorldView world = _views.World;
            if (world == null)
            {
                return 0;
            }

            // The active list is not in slot order: walk the slots and look the views up.
            int written = 0;
            foreach (int slot in world.Entities.Units.Slots)
            {
                if (written >= into.Length)
                {
                    break;
                }

                ref readonly UnitData unit = ref world.Entities.Units.Read(slot);
                if (unit.Owner != tribe || unit.Definition != definition || unit.InBuilding)
                {
                    continue;
                }

                EntityId id = world.Entities.Units.IdAt(slot);
                if (_views.ViewOf(id) is IScreenPickable pickable && pickable.TryGetScreenRect(projector, out ScreenRect rect)
                    && rect.Overlaps(projector.PixelRect) && !IsCovered(ground, rect))
                {
                    into[written++] = id;
                }
            }

            return written;
        }

        private static bool IsCovered(IGroundDepth ground, in ScreenRect rect) =>
            ground != null
            && ground.TryGroundDepth(new Vector2((rect.XMin + rect.XMax) * 0.5f, rect.YMin + (rect.Height * 0.25f)), out float depth)
            && PointerOcclusion.Hides(depth, rect.Depth);
    }
}
