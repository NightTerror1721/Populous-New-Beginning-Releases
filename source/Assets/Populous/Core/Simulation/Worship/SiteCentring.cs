using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Entities;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Worship
{
    /// <summary>
    /// Saves from before 0.1.6: their procedural maps have the stone heads on the corner of their cells, off the middle of the
    /// people who pray there. They are put on the centre (<see cref="EntityRegistry.SceneryPlace"/>), where sites are created
    /// since; who already kneels goes to its new position after its next rest (<see cref="Behaviours.Activities.WorshipActivity"/>).
    /// It looks at where the sites stand, not at the save's layout, so a save of today is left as it is.
    /// </summary>
    internal static class SiteCentring
    {
        /// <summary>Puts every worship site of <paramref name="world"/>, just loaded, on the centre of its cell.</summary>
        internal static void Convert(World world)
        {
            EntityRegistry entities = world.Entities;
            var ground = new TerrainSampler(world.Map);
            for (int slot = 0; slot < entities.Scenery.HighWater; slot++)
            {
                if (!entities.Scenery.IsAliveSlot(slot))
                {
                    continue;
                }

                ref SceneryData site = ref entities.Scenery.AtSlot(slot);
                WorldCoord from = site.Transform.Position;
                WorldCoord place = entities.SceneryPlace(site.Definition, from);
                if (place == from)
                {
                    continue;
                }

                // On the same cell, so no index changes; written straight, so nobody sees it slide.
                int altitude = site.Transform.Altitude + ground.HeightAt(place) - ground.HeightAt(from);
                site.Transform = EntityTransform.Placed(place, altitude, site.Transform.Heading);
                world.Visibility.Memory?.ConvertPlace(entities.Scenery.IdAt(slot), place);
            }
        }
    }
}
