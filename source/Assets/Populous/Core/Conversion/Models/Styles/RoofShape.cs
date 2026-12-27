namespace Populous.Conversion.Models.Styles
{
    /// <summary>How a style bends the roofs (<see cref="StyleShaper.Reshape"/>).</summary>
    internal struct RoofShape
    {
        /// <summary>Scale of a roof above its eaves.</summary>
        public double Height;

        /// <summary>Bulge half-way up (0 … 1).</summary>
        public double Bell;

        /// <summary>Outward push of the eaves, as a part of the radius.</summary>
        public double Flare;

        /// <summary>How much lower the eaves hang, in model units.</summary>
        public double Drop;

        /// <summary>Turn at the peak, in radians.</summary>
        public double Twist;

        /// <summary>Lean of the peak, as a part of the roof's height.</summary>
        public double Sweep;
    }
}
