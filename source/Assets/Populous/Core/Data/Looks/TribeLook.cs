using System;

namespace Populous.Data.Looks
{
    /// <summary>
    /// What a tribe looks like in a match (plan F19.4): its colour (an id of <c>colours.json</c>), its shaman design (1-8)
    /// and its building style (1-8). The style is gameplay data too: it picks the layer of the building models, whose points
    /// the simulation uses. Immutable value.
    /// </summary>
    public readonly struct TribeLook : IEquatable<TribeLook>
    {
        /// <summary>Shaman designs (1 … 8: the four original shamans and the four of the 1.5).</summary>
        public const int ShamanDesigns = 8;

        /// <summary>Building styles (1 … 8: the four tribe layers of the original models and the four new styles).</summary>
        public const int BuildingStyles = 8;

        /// <summary>A look.</summary>
        /// <exception cref="ArgumentException">An empty colour id, or a design or style out of range.</exception>
        public TribeLook(string colourId, int shamanDesign, int buildingStyle)
        {
            if (string.IsNullOrEmpty(colourId))
            {
                throw new ArgumentException("a look names its colour", nameof(colourId));
            }

            CheckShaman(shamanDesign);
            CheckStyle(buildingStyle);
            ColourId = colourId;
            ShamanDesign = shamanDesign;
            BuildingStyle = buildingStyle;
        }

        /// <summary>Id of the colour.</summary>
        public string ColourId { get; }

        /// <summary>Shaman design, 1 … 8.</summary>
        public int ShamanDesign { get; }

        /// <summary>Building style, 1 … 8.</summary>
        public int BuildingStyle { get; }

        /// <summary>Layer (0 … 7) of the models for the building style.</summary>
        public int BuildingLayer => BuildingStyle - 1;

        /// <summary>True for <c>default</c> (no look).</summary>
        public bool IsNone => ColourId == null;

        /// <summary>Throws unless <paramref name="design"/> is 1 … 8.</summary>
        public static void CheckShaman(int design)
        {
            if (design < 1 || design > ShamanDesigns)
            {
                throw new ArgumentException("shaman design " + design + " is not 1 … " + ShamanDesigns);
            }
        }

        /// <summary>Throws unless <paramref name="style"/> is 1 … 8.</summary>
        public static void CheckStyle(int style)
        {
            if (style < 1 || style > BuildingStyles)
            {
                throw new ArgumentException("building style " + style + " is not 1 … " + BuildingStyles);
            }
        }

        public bool Equals(TribeLook other) =>
            string.Equals(ColourId, other.ColourId, StringComparison.Ordinal) && ShamanDesign == other.ShamanDesign && BuildingStyle == other.BuildingStyle;

        public override bool Equals(object obj) => obj is TribeLook other && Equals(other);

        public override int GetHashCode() => ((ColourId?.GetHashCode() ?? 0) * 31) ^ (ShamanDesign * 7) ^ BuildingStyle;

        public override string ToString() => ColourId + "/shaman " + ShamanDesign + "/style " + BuildingStyle;
    }
}
