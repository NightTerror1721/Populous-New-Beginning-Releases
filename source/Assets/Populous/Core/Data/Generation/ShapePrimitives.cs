namespace Populous.Data.Generation
{
    /// <summary>Potential bumps shared by the algorithms and the handicap discs (plan F19.6 §3.7), Q16.</summary>
    public static class ShapePrimitives
    {
        /// <summary>weight · max(0, 1 − (d/radius)²) of the wrapped distance from (x, z) to the centre.</summary>
        public static int Disc(int x, int z, int cx, int cz, int radius, int weight, int side)
        {
            int d = Fx.Div(TorusMath.Distance(x, z, cx, cz, side), radius);
            int v = Fx.One - Fx.Mul(d, d);
            return v <= 0 ? 0 : Fx.Mul(weight, v);
        }

        /// <summary>weight · max(0, 1 − (d/radius)²) of the distance from (x, z) to the segment a–b.</summary>
        public static int Arm(int x, int z, int ax, int az, int bx, int bz, int radius, int weight, int side)
        {
            int d = Fx.Div(TorusMath.SegmentDistance(x, z, ax, az, bx, bz, side), radius);
            int v = Fx.One - Fx.Mul(d, d);
            return v <= 0 ? 0 : Fx.Mul(weight, v);
        }
    }
}
