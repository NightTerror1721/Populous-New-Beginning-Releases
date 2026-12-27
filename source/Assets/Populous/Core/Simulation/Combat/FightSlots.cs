using Populous.Core.Mathematics;
using Populous.Core.Spatial;

namespace Populous.Simulation.Combat
{
    /// <summary>
    /// Where each fighter of a fight stands: slot 0 (the anchor) at the centre; with two fighters slot 1 on the ring at the
    /// fight's angle; with three at the angle and a quarter turn on; with four at the angle, a third and two thirds of a turn
    /// on; with five or six every fighter at the centre.
    /// </summary>
    public static class FightSlots
    {
        /// <summary>The spot of <paramref name="slot"/> in a fight of <paramref name="count"/> fighters.</summary>
        public static WorldCoord Point(MapMetrics metrics, WorldCoord centre, int angle, int slot, int count, int ringRadius)
        {
            if (slot <= 0 || count < 2 || count > 4)
            {
                return centre;
            }

            int offset;
            switch (count)
            {
                case 2:
                    offset = 0;
                    break;
                case 3:
                    offset = slot == 1 ? 0 : 0x200;
                    break;
                default:
                    offset = slot == 1 ? 0 : slot == 2 ? 0x2aa : 0x555;
                    break;
            }

            Angle a = Angle.FromSteps((angle + offset) & Angle.StepMask);
            int x = (int)(((long)ringRadius * a.Sin().Raw) >> Fixed32.FractionBits);
            int z = (int)(((long)ringRadius * a.Cos().Raw) >> Fixed32.FractionBits);
            return metrics.Wrap(centre + WorldOffset.FromUnits(x, z));
        }
    }
}
