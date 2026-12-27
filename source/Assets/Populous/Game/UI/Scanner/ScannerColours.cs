using System;
using Populous.Data.Ui;
using UnityEngine;

namespace Populous.UI.Scanner
{
    /// <summary>
    /// The scanner's colours for one world (plan F13.5): every rule of <see cref="ScannerSettings"/> resolved through the
    /// world's palette. Tribe colours are the original's palette indices (in the original: circle, person, building; tribes 5–8
    /// the same shades of their ramps); without a palette they come from the tribes' own colours (<c>tribes.json</c>), darker
    /// for the circle and the buildings. Tribe <see cref="NoTribe"/> is the neutral owner.
    /// </summary>
    public sealed class ScannerColours
    {
        /// <summary>Tribe columns of the tables: 8 tribes + neutral.</summary>
        public const int TribeColumns = 9;

        /// <summary>The neutral column.</summary>
        public const int NoTribe = 8;

        /// <summary>Dot kinds.</summary>
        public const int KindCount = 5;

        private static readonly Color32 Missing = new Color32(255, 0, 255, 255);
        private readonly Color32[] _fill = new Color32[KindCount * TribeColumns];
        private readonly Color32[] _outline = new Color32[KindCount * TribeColumns];
        private readonly Color32[] _circle = new Color32[TribeColumns];

        /// <summary>
        /// The shades of a colour that is not classic for the tribe rules' slots (circle, person, building): blue's (palette 219,
        /// 223, 218 = its ramp 216 + 3, 7, 2).
        /// </summary>
        public static readonly int[] OtherShades = { 3, 7, 2 };

        /// <summary>
        /// Resolves <paramref name="settings"/> with <paramref name="palette"/> (256 colours, or empty) and <paramref name="tribeColours"/>
        /// (by tribe index; used without a palette). With <paramref name="tribes"/> (the match's colours, plan F19.4.5) a tribe
        /// rule follows the tribe's colour: a classic colour takes that colour's original palette entries, any other its ramp at
        /// <see cref="OtherShades"/>.
        /// </summary>
        public ScannerColours(ScannerSettings settings, ReadOnlySpan<Color32> palette, ReadOnlySpan<Color32> tribeColours,
            Populous.Data.Appearance.TribePalette tribes = null)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            for (int t = 0; t < TribeColumns; t++)
            {
                for (int k = 0; k < KindCount; k++)
                {
                    ScannerDotStyle style = settings.Dot((ScannerDotKind)k);
                    if (style != null)
                    {
                        _fill[(k * TribeColumns) + t] = Resolve(settings, style.Colour, t, palette, tribeColours, tribes);
                        _outline[(k * TribeColumns) + t] = Resolve(settings, style.OutlineColour, t, palette, tribeColours, tribes);
                    }
                }

                _circle[t] = Resolve(settings, settings.CircleColour, t, palette, tribeColours, tribes);
            }

            Arrow = Resolve(settings, settings.ArrowColour, NoTribe, palette, tribeColours);
        }

        /// <summary>The north arrow's colour.</summary>
        public Color32 Arrow { get; }

        /// <summary>Fill by [kind × <see cref="TribeColumns"/> + tribe].</summary>
        public ReadOnlySpan<Color32> Fills => _fill;

        /// <summary>Ring colour by [kind × <see cref="TribeColumns"/> + tribe].</summary>
        public ReadOnlySpan<Color32> Outlines => _outline;

        /// <summary>The fill of <paramref name="kind"/> for tribe index <paramref name="tribe"/> (<see cref="NoTribe"/>: neutral).</summary>
        public Color32 Fill(ScannerDotKind kind, int tribe) => _fill[((int)kind * TribeColumns) + Column(tribe)];

        /// <summary>The player circle's colour of tribe index <paramref name="tribe"/>.</summary>
        public Color32 Circle(int tribe) => _circle[Column(tribe)];

        /// <summary>Resolves one rule for tribe index <paramref name="tribe"/>.</summary>
        public static Color32 Resolve(ScannerSettings settings, ScannerColour colour, int tribe, ReadOnlySpan<Color32> palette,
            ReadOnlySpan<Color32> tribeColours, Populous.Data.Appearance.TribePalette tribes = null)
        {
            switch (colour.Kind)
            {
                case ScannerColourKind.Rgb:
                    return new Color32((byte)(colour.Value >> 16), (byte)(colour.Value >> 8), (byte)colour.Value, 255);
                case ScannerColourKind.Palette:
                    return palette.Length > colour.Value ? Opaque(palette[colour.Value]) : Grey(colour.Value);
                default:
                    if (tribe < 0 || tribe >= NoTribe)
                    {
                        return Missing;
                    }

                    if (tribes != null && tribes.ColourOf(Populous.Core.Identity.TribeId.FromIndex(tribe)) != null)
                    {
                        return OfColour(settings, colour.Value, tribe, palette, tribes);
                    }

                    if (palette.Length >= 256 && tribe < settings.TribeCount)
                    {
                        return Opaque(palette[settings.TribeColour(tribe, colour.Value)]);
                    }

                    Color32 own = tribe < tribeColours.Length ? tribeColours[tribe] : Missing;
                    int shade = colour.Value == 1 ? 256 : colour.Value == 0 ? 218 : 180;
                    return new Color32((byte)((own.r * shade) >> 8), (byte)((own.g * shade) >> 8), (byte)((own.b * shade) >> 8), 255);
            }
        }

        // A tribe rule's slot in the tribe's own colour: a classic colour's original entry (in this world's palette), else its ramp.
        private static Color32 OfColour(ScannerSettings settings, int slot, int tribe, ReadOnlySpan<Color32> palette,
            Populous.Data.Appearance.TribePalette tribes)
        {
            var id = Populous.Core.Identity.TribeId.FromIndex(tribe);
            int classic = tribes.ClassicIndex(id);
            if (classic >= 0 && classic < settings.TribeCount && palette.Length >= 256)
            {
                return Opaque(palette[settings.TribeColour(classic, slot)]);
            }

            int shade = OtherShades[Math.Max(0, Math.Min(OtherShades.Length - 1, slot))];
            tribes.TryShade(id, shade, out uint rgb);
            return new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
        }

        private static int Column(int tribe) => tribe >= 0 && tribe < NoTribe ? tribe : NoTribe;

        private static Color32 Opaque(Color32 c) => new Color32(c.r, c.g, c.b, 255);

        private static Color32 Grey(int v) => new Color32((byte)v, (byte)v, (byte)v, 255);
    }
}
