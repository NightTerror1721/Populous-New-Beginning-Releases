using Populous.Core.Spatial;

namespace Populous.Presentation.Effects
{
    /// <summary>
    /// One blast turn's jolt: every building and tree or fire whose cell is in rings 0 … <see cref="Rings"/> of the blast's
    /// cell, not already jolting, bends its vertices above its base away from the blast cell's centre for three drawn frames.
    /// </summary>
    public struct BlastJolt
    {
        /// <summary>The blast's point (its cell's centre is the jolt's centre).</summary>
        public WorldCoord Centre;

        /// <summary>The blast's rings this turn (cells whose ⌊√(dx² + dz²)⌋ ≤ this).</summary>
        public int Rings;

        /// <summary>Push at full height and no distance, in half world units (20).</summary>
        public int Strength;

        /// <summary>Distance at which the push falls to nothing, in half world units (1,024 = 4 cells).</summary>
        public int Reach;

        /// <summary>
        /// The 1.5's push of a vertex <paramref name="height"/> height units above the object's base at <paramref name="distance"/>
        /// half units from the centre, on drawn frame <paramref name="frame"/> (1 … 3: shifts 1, 2, 3), in half world units:
        /// ((reach² − min(d², reach²)) · ⌊min(h, 256) · strength / 256⌋ / reach²) >> frame.
        /// </summary>
        public static int Push(int strength, int reach, int distance, int height, int frame)
        {
            if (height <= 0 || frame < 1 || frame > 3)
            {
                return 0;
            }

            long reach2 = (long)reach * reach;
            long d2 = System.Math.Min((long)distance * distance, reach2);
            long weight = System.Math.Min(height, 256) * strength / 256;
            return reach2 == 0 ? 0 : (int)((((reach2 - d2) * weight) / reach2) >> frame);
        }
    }
}
