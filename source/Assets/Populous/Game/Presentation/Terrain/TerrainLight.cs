namespace Populous.Presentation.Terrain
{
    /// <summary>
    /// The light the ground is shaded with: a light vector (<see cref="AlongX"/>, <see cref="AlongZ"/>,
    /// <see cref="Constant"/>), a <see cref="Divisor"/> and a <see cref="BaseLevel"/>. The original uses (147, 147, 147), 350
    /// and 128 in a normal game; its turning-sun option changes the vector (a later phase can add it as another light).
    /// </summary>
    public readonly struct TerrainLight
    {
        /// <summary>A light.</summary>
        /// <exception cref="System.ArgumentOutOfRangeException"><paramref name="divisor"/> is 0 or less.</exception>
        public TerrainLight(int alongX, int alongZ, int constant, int divisor, int baseLevel, int objectShadowStep = 16)
        {
            ObjectShadowStep = objectShadowStep;
            if (divisor <= 0)
            {
                throw new System.ArgumentOutOfRangeException(nameof(divisor), divisor, "the divisor must be positive");
            }

            AlongX = alongX;
            AlongZ = alongZ;
            Constant = constant;
            Divisor = divisor;
            BaseLevel = baseLevel;
        }

        /// <summary>The light of a normal game.</summary>
        public static TerrainLight Original => new TerrainLight(147, 147, 147, 350, 128);

        /// <summary>
        /// Light added per unit of a point's object shadow (<see cref="ObjectShadowMap"/>): the original's <c>(n + 8) × 16</c>
        /// (a higher light is darker).
        /// </summary>
        public int ObjectShadowStep { get; }

        /// <summary>The light of a point with <paramref name="shade"/> and object shadow <paramref name="shadow"/>, 0 … 255.</summary>
        public int WithShadow(int shade, int shadow)
        {
            int value = shade + (shadow * ObjectShadowStep);
            return value > 255 ? 255 : value;
        }

        /// <summary>Weight of the drop towards +x.</summary>
        public int AlongX { get; }

        /// <summary>Weight of the rise towards +z.</summary>
        public int AlongZ { get; }

        /// <summary>Constant term.</summary>
        public int Constant { get; }

        /// <summary>Divisor of the sum.</summary>
        public int Divisor { get; }

        /// <summary>Light of flat ground (the original's <c>(0 + 8) × 16</c>: no building light).</summary>
        public int BaseLevel { get; }

        /// <summary>
        /// Light 0 … 255 of a point of height <paramref name="height"/> whose neighbours at +z and +x have the given
        /// heights: <c>(C + (h(z+1) − h)·B − A·(h − h(x+1))) / D + base</c>, truncated towards zero like the original.
        /// </summary>
        public int Shade(int height, int heightPlusZ, int heightPlusX)
        {
            int value = ((Constant + ((heightPlusZ - height) * AlongZ) - (AlongX * (height - heightPlusX))) / Divisor) + BaseLevel;
            return value < 0 ? 0 : value > 255 ? 255 : value;
        }
    }
}
