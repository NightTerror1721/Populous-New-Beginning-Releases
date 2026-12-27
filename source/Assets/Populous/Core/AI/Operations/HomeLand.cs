using Populous.Core.Spatial;
using Populous.Simulation;
using Populous.Simulation.Entities;

namespace Populous.AI.Operations
{
    /// <summary>
    /// The land a tribe's base stands on. The centre of a base is the middle of its buildings and may fall in the water (an island shaped like a
    /// ring, two shores of a bay): then nothing can be reached from it, and the own building nearest to it stands for it.
    /// </summary>
    internal static class HomeLand
    {
        /// <summary>A point of the base on dry land: its centre, else the nearest own building; the centre when there is neither.</summary>
        public static WorldCoord Point(in AiContext context, BaseLayout layout)
        {
            Find(context, layout, out WorldCoord point);
            return point;
        }

        /// <summary>The land mass the base stands on; -1 = none.</summary>
        public static int Mass(in AiContext context, BaseLayout layout) => Find(context, layout, out _);

        private static int Find(in AiContext context, BaseLayout layout, out WorldCoord point)
        {
            IWorldView view = context.View;
            point = layout.Centre;
            int mass = context.Map.LandmassOf(view, layout.Centre);
            if (mass >= 0)
            {
                return mass;
            }

            int nearest = int.MaxValue;
            EntityPoolView<BuildingData> buildings = view.Entities.Buildings;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (!buildings.IsAliveSlot(slot) || buildings.Read(slot).Owner != context.Tribe)
                {
                    continue;
                }

                WorldCoord at = buildings.Read(slot).Transform.Position;
                int distance = view.Map.Metrics.DistanceUnits(layout.Centre, at);
                int on = distance < nearest ? context.Map.LandmassOf(view, at) : -1;
                if (on >= 0)
                {
                    nearest = distance;
                    mass = on;
                    point = at;
                }
            }

            return mass;
        }
    }
}
