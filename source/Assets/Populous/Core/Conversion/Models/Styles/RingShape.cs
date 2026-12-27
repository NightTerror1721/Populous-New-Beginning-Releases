namespace Populous.Conversion.Models.Styles
{
    /// <summary>
    /// How a style moves a roof's eaves, crown and apex and the walls below. Lengths are parts of the roof's height for a
    /// building (<see cref="StyleShaper.Rings"/>) and model units for the temple (<see cref="StyleShaper.Temple"/>).
    /// </summary>
    internal sealed class RingShape
    {
        /// <summary>Scale of the eaves' radius.</summary>
        public double EaveRadius = 1.0;

        /// <summary>Move of the eaves.</summary>
        public double EaveRise;

        /// <summary>Scale of the top ring's radius.</summary>
        public double TopRadius = 1.0;

        /// <summary>Move of the top ring.</summary>
        public double TopRise;

        /// <summary>Move of the apex.</summary>
        public double ApexRise;

        /// <summary>Scale of the walls' height.</summary>
        public double BodyHeight = 1.0;

        /// <summary>Scale of the walls' radius.</summary>
        public double BodyRadius = 1.0;

        /// <summary>Scale of the poles' circle (temple only).</summary>
        public double PoleRadius = 1.0;

        /// <summary>The same shape with other eaves.</summary>
        public RingShape WithEaves(double radius, double rise)
        {
            var copy = (RingShape)MemberwiseClone();
            copy.EaveRadius = radius;
            copy.EaveRise = rise;
            return copy;
        }
    }
}
