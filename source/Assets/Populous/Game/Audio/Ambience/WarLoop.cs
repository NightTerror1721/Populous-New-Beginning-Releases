using System;
using Populous.Audio.Spatial;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Combat;

namespace Populous.Audio.Ambience
{
    /// <summary>
    /// The battle roar's volume: each world update counts the fights; from the <c>from</c>th on each adds gain · 127 /
    /// <c>share</c> (gain from its distance to the listener, 0 beyond the range); volume = min(sum, 127), 0 = no roar. Fights
    /// the fog of war hides (<see cref="SoundSight"/>) do not count. Pure.
    /// </summary>
    public static class WarLoop
    {
        /// <summary>The roar's volume, 0 … 127, for <paramref name="fights"/> heard from <paramref name="listener"/>.</summary>
        public static int Volume(IFightStoreView fights, in MapMetrics metrics, WorldCoord listener, int range, int from, int share,
            SoundSight sight = null)
        {
            if (fights == null || share <= 0)
            {
                return 0;
            }

            int count = 0;
            int sum = 0;
            for (int f = 0; f < fights.Capacity; f++)
            {
                if (!fights.IsActive(f))
                {
                    continue;
                }

                if (sight != null && !sight.Hears(fights.Get(f).SideA, EntityId.None, fights.Get(f).Centre)
                    && !sight.Hears(fights.Get(f).SideB, EntityId.None, fights.Get(f).Centre))
                {
                    continue;
                }

                count++;
                if (count < from)
                {
                    continue;
                }

                int gain = SpatialMath.Gain(SpatialMath.DistanceSquared(metrics, listener, fights.Get(f).Centre), range);
                sum += (int)(((long)gain * 127) >> 16) / share;
            }

            return Math.Min(sum, 127);
        }
    }
}
