using System;

namespace Populous.Data.Looks
{
    /// <summary>
    /// A partial look (plan F19.4, D7): what a level or the match setup changes; a null field keeps the value below it
    /// (defaults → level → setup). Immutable.
    /// </summary>
    public sealed class TribeLookOverride : IEquatable<TribeLookOverride>
    {
        /// <summary>An override.</summary>
        /// <exception cref="ArgumentException">An empty colour id (use null), or a design or style out of range.</exception>
        public TribeLookOverride(string colourId, int? shamanDesign, int? buildingStyle)
        {
            if (colourId != null && colourId.Length == 0)
            {
                throw new ArgumentException("an empty colour id: leave it null to keep the colour", nameof(colourId));
            }

            if (shamanDesign.HasValue)
            {
                TribeLook.CheckShaman(shamanDesign.Value);
            }

            if (buildingStyle.HasValue)
            {
                TribeLook.CheckStyle(buildingStyle.Value);
            }

            ColourId = colourId;
            ShamanDesign = shamanDesign;
            BuildingStyle = buildingStyle;
        }

        /// <summary>The colour id, or null to keep it.</summary>
        public string ColourId { get; }

        /// <summary>The shaman design, or null to keep it.</summary>
        public int? ShamanDesign { get; }

        /// <summary>The building style, or null to keep it.</summary>
        public int? BuildingStyle { get; }

        /// <summary>True when it changes nothing.</summary>
        public bool IsEmpty => ColourId == null && !ShamanDesign.HasValue && !BuildingStyle.HasValue;

        /// <summary><paramref name="look"/> with this override's fields applied.</summary>
        public TribeLook ApplyTo(TribeLook look) =>
            new TribeLook(ColourId ?? look.ColourId, ShamanDesign ?? look.ShamanDesign, BuildingStyle ?? look.BuildingStyle);

        public bool Equals(TribeLookOverride other) =>
            other != null && string.Equals(ColourId, other.ColourId, StringComparison.Ordinal) && ShamanDesign == other.ShamanDesign
            && BuildingStyle == other.BuildingStyle;

        public override bool Equals(object obj) => Equals(obj as TribeLookOverride);

        public override int GetHashCode() => ((ColourId?.GetHashCode() ?? 0) * 31) ^ ((ShamanDesign ?? 0) * 7) ^ (BuildingStyle ?? 0);
    }
}
