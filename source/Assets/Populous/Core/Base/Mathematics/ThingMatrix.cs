namespace Populous.Core.Mathematics
{
    /// <summary>
    /// The original's 3 × 3 rotation matrix of a drawn thing, rows of 1.14 fixed point (re-orthonormalised). Integer math only,
    /// bit for bit (sines are the table's >> 2, square roots floored, products shifted after each sum). Rows: 0 = x (across), 1
    /// = y (up), 2 = z (ahead); a point is turned as M · p.
    /// </summary>
    public struct ThingMatrix
    {
        /// <summary>1 in the matrix's fixed point.</summary>
        public const int One = 0x4000;

        private const int Shift = 14;

        /// <summary>Row 0 (x, across): its x, y and z terms.</summary>
        public int M00, M01, M02;

        /// <summary>Row 1 (y, up): its x, y and z terms.</summary>
        public int M10, M11, M12;

        /// <summary>Row 2 (z, ahead): its x, y and z terms.</summary>
        public int M20, M21, M22;

        /// <summary>The identity.</summary>
        public static ThingMatrix Identity => new ThingMatrix { M00 = One, M11 = One, M22 = One };

        public static ThingMatrix Oriented(int heading, int pitch, int roll)
        {
            ThingMatrix m = Identity;
            m.Pitch(pitch);
            m.Roll(roll);
            m.TurnAboutUp(-heading);
            return m;
        }

        /// <summary>M = Rx(angle) · M (in the original: rows (1, 0, 0), (0, c, −s), (0, s, c)).</summary>
        public void Pitch(int angle)
        {
            int s = Sin(angle);
            int c = Cos(angle);
            Premultiply(One, 0, 0, 0, c, -s, 0, s, c);
        }

        /// <summary>M = Rz(angle) · M (in the original: rows (c, −s, 0), (s, c, 0), (0, 0, 1)).</summary>
        public void Roll(int angle)
        {
            int s = Sin(angle);
            int c = Cos(angle);
            Premultiply(c, -s, 0, s, c, 0, 0, 0, One);
        }

        /// <summary>
        /// Turns rows 0 and 2 by <paramref name="angle"/> about row 1 (in the original: the axis-angle matrix of row 1), then
        /// rebuilds the frame: row 2 normalised, row 1 = row 2 × row 0 normalised, row 0 = row 1 × row 2 normalised.
        /// </summary>
        public void TurnAboutUp(int angle)
        {
            int s = Sin(angle);
            int c = Cos(angle);
            int x = M10, y = M11, z = M12;
            int xx = (x * x) >> Shift;
            int yy = (y * y) >> Shift;
            int zz = (z * z) >> Shift;
            int r00 = (((One - xx) * c) >> Shift) + xx;
            int r11 = (((One - yy) * c) >> Shift) + yy;
            int r22 = (((One - zz) * c) >> Shift) + zz;
            int t = One - c;
            int xyt = (((x * y) >> Shift) * t) >> Shift;
            int sz = (s * z) >> Shift;
            int zxt = (((z * x) >> Shift) * t) >> Shift;
            int sy = (s * y) >> Shift;
            int zyt = (((z * y) >> Shift) * t) >> Shift;
            int sx = (s * x) >> Shift;
            int r01 = xyt - sz, r10 = sz + xyt;
            int r02 = zxt + sy, r20 = zxt - sy;
            int r12 = zyt - sx, r21 = zyt + sx;

            int a0 = M00, a1 = M01, a2 = M02;
            M00 = ((r01 * a1) + (r02 * a2) + (a0 * r00)) >> Shift;
            M01 = ((r11 * a1) + (r12 * a2) + (r10 * a0)) >> Shift;
            M02 = ((r22 * a2) + (r20 * a0) + (r21 * a1)) >> Shift;
            int b0 = M20, b1 = M21, b2 = M22;
            M20 = ((r01 * b1) + (r02 * b2) + (b0 * r00)) >> Shift;
            M21 = ((r11 * b1) + (r12 * b2) + (r10 * b0)) >> Shift;
            M22 = ((r22 * b2) + (r20 * b0) + (r21 * b1)) >> Shift;

            Normalise(ref M20, ref M21, ref M22);
            M10 = ((M21 * M02) - (M22 * M01)) >> Shift;
            M11 = ((M22 * M00) - (M20 * M02)) >> Shift;
            M12 = ((M20 * M01) - (M21 * M00)) >> Shift;
            Normalise(ref M10, ref M11, ref M12);
            M00 = ((M22 * M11) - (M21 * M12)) >> Shift;
            M01 = ((M20 * M12) - (M22 * M10)) >> Shift;
            M02 = ((M21 * M10) - (M20 * M11)) >> Shift;
            Normalise(ref M00, ref M01, ref M02);
        }

        /// <summary>Row 0 · p (in the original: the turned point's x, before the doubling into world units).</summary>
        public int X(int px, int py, int pz) => ((pz * M02) + (py * M01) + (px * M00)) >> Shift;

        /// <summary>Row 1 · p (up).</summary>
        public int Y(int px, int py, int pz) => ((pz * M12) + (py * M11) + (px * M10)) >> Shift;

        /// <summary>Row 2 · p (ahead).</summary>
        public int Z(int px, int py, int pz) => ((pz * M22) + (py * M21) + (px * M20)) >> Shift;

        private static int Sin(int steps) => TrigTables.Sine[steps & Angle.StepMask] >> 2;

        private static int Cos(int steps) => TrigTables.Sine[(steps + Angle.QuarterTurn) & Angle.StepMask] >> 2;

        // M = R · M (shifted after the sum).
        private void Premultiply(int r00, int r01, int r02, int r10, int r11, int r12, int r20, int r21, int r22)
        {
            int m00 = M00, m01 = M01, m02 = M02, m10 = M10, m11 = M11, m12 = M12, m20 = M20, m21 = M21, m22 = M22;
            M00 = ((r01 * m10) + (m00 * r00) + (m20 * r02)) >> Shift;
            M01 = ((m01 * r00) + (r02 * m21) + (r01 * m11)) >> Shift;
            M02 = ((m02 * r00) + (m12 * r01) + (r02 * m22)) >> Shift;
            M10 = ((r10 * m00) + (r12 * m20) + (m10 * r11)) >> Shift;
            M11 = ((r11 * m11) + (r12 * m21) + (m01 * r10)) >> Shift;
            M12 = ((r12 * m22) + (m12 * r11) + (m02 * r10)) >> Shift;
            M20 = ((r20 * m00) + (r21 * m10) + (m20 * r22)) >> Shift;
            M21 = ((m01 * r20) + (m21 * r22) + (r21 * m11)) >> Shift;
            M22 = ((m12 * r21) + (r20 * m02) + (m22 * r22)) >> Shift;
        }

        private static void Normalise(ref int x, ref int y, ref int z)
        {
            int length = (int)IntMath.Sqrt((uint)((x * x) + (y * y) + (z * z)));
            if (length == 0)
            {
                return;
            }

            x = (x << Shift) / length;
            y = (y << Shift) / length;
            z = (z << Shift) / length;
        }
    }
}
