using System;
using System.Collections.Generic;
using Populous.Formats.Graphics;
using Populous.Formats.Text;

namespace Populous.Conversion.FrontEnd
{
    /// <summary>
    /// The original's front-end sprite fonts (<c>data/fenew</c>) as distance-field sheets (plan F13.2, D18, Q20 a):
    /// <c>FrontEnd-*</c> from the 1.5's hi-res <c>felo66*</c> glyphs (54 px), coloured by the roles <c>ft</c>, <c>lo</c>,
    /// <c>hi</c> and <c>ti</c> of the 33 px glyphs (a copy without the 1.5 has only those: <c>felo33*</c> smoothed ×2), and
    /// <c>Tooltip-*</c> from <c>fett*</c> (10 px) smoothed ×4, role <c>tt</c>.
    /// </summary>
    public static class FrontEndFontConverter
    {
        private static readonly (string Family, (string Stem, int Doublings)[] Shapes, (string Role, string Sample)[] Roles)[] Families =
        {
            ("FrontEnd", new[] { ("felo66", 0), ("felo33", 1) }, new[] { ("ft", "feft33"), ("lo", "felo33"), ("hi", "fehi33"), ("ti", "feti33") }),
            ("Tooltip", new[] { ("fett", 2) }, new[] { ("tt", "fett") }),
        };

        private static readonly FrontEndCharset[] Charsets = { FrontEndCharset.Western, FrontEndCharset.EastEuropean, FrontEndCharset.Cyrillic };

        /// <summary>The font files no copy can do without: the 33 px ones stand in for the 66 px ones.</summary>
        internal static IReadOnlyList<string> RequiredFiles { get; } = ListRequired();

        /// <summary>Both families.</summary>
        /// <exception cref="OriginalFileMissingException">A font or the palette is missing.</exception>
        /// <exception cref="Populous.Formats.Binary.OriginalFormatException">A file is damaged.</exception>
        public static IEnumerable<FrontEndFont> Convert(IOriginalFiles files)
        {
            OriginalPalette palette = FrontEndFiles.Palette(files, FrontEndFiles.MainPalette)
                ?? throw new OriginalFileMissingException(FrontEndFiles.Folder + FrontEndFiles.MainPalette);
            foreach ((string family, (string Stem, int Doublings)[] shapes, (string Role, string Sample)[] roleSamples) in Families)
            {
                (string shape, int doublings) = Array.Find(shapes, s => HasAll(files, s.Stem));
                shape ??= shapes[0].Stem; // the message names the best one
                var sheets = new List<GlyphSheet>();
                foreach (FrontEndCharset charset in Charsets)
                {
                    sheets.Add(GlyphSheet.Render(family + "-" + FrontEndFontMap.Suffix(charset), GlyphSet.Read(Bank(files, shape, charset), charset, doublings)));
                }

                var roles = new List<ColourRamp>();
                foreach ((string role, string sample) in roleSamples)
                {
                    roles.Add(ColourRamp.Sample(family + "-" + role, Bank(files, sample, FrontEndCharset.Western), palette));
                }

                yield return new FrontEndFont(family, sheets, roles);
            }
        }

        private static IReadOnlyList<string> ListRequired()
        {
            var files = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach ((_, (string Stem, int Doublings)[] shapes, (string Role, string Sample)[] roles) in Families)
            {
                foreach (FrontEndCharset charset in Charsets)
                {
                    files.Add(FileOf(shapes[shapes.Length - 1].Stem, charset));
                }

                foreach ((_, string sample) in roles)
                {
                    files.Add(FileOf(sample, FrontEndCharset.Western));
                }
            }

            return new List<string>(files);
        }

        private static string FileOf(string stem, FrontEndCharset charset) => stem + FrontEndFontMap.Suffix(charset) + ".spr";

        private static bool HasAll(IOriginalFiles files, string stem) =>
            Array.TrueForAll(Charsets, charset => files.Exists(FrontEndFiles.Folder + FileOf(stem, charset)));

        private static OriginalSpriteBank Bank(IOriginalFiles files, string stem, FrontEndCharset charset)
        {
            string name = FileOf(stem, charset);
            return FrontEndFiles.Bank(files, name) ?? throw new OriginalFileMissingException(FrontEndFiles.Folder + name);
        }
    }
}
