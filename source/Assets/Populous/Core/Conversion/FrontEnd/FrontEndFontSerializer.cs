using System;
using System.Collections.Generic;
using BinJson2;
using Populous.Data.Content;

namespace Populous.Conversion.FrontEnd
{
    /// <summary>
    /// A converted font as bytes, one bare BinJson2 object: everything the game needs to build its font asset. A glyph is
    /// written as <c>[character, advance, bearing x, bearing y, width, height, x, y]</c>; its ink is only on the sheet.
    /// </summary>
    public static class FrontEndFontSerializer
    {
        private const int GlyphNumbers = 8;

        /// <summary>Key of a font family in the pack.</summary>
        public static string KeyOf(string family) => "Fonts/" + family;

        /// <summary>Writes a font.</summary>
        public static byte[] ToBytes(FrontEndFont font)
        {
            using (var writer = new BJWriter())
            {
                writer.BeginObject(3);
                writer.Write("family", font.Family);
                writer.BeginArray("sheets", font.Sheets.Count);
                foreach (GlyphSheet sheet in font.Sheets)
                {
                    WriteSheet(writer, sheet);
                }

                writer.EndArray();
                writer.BeginArray("roles", font.Roles.Count);
                foreach (ColourRamp role in font.Roles)
                {
                    writer.BeginObject(3);
                    writer.Write("name", role.Name);
                    writer.WriteBinary("face", role.Face.Rgba);
                    writer.WriteBinary("outline", new[] { role.Outline.R, role.Outline.G, role.Outline.B });
                    writer.EndObject();
                }

                writer.EndArray();
                writer.EndObject();
                return writer.ToArray();
            }
        }

        /// <summary>Reads what <see cref="ToBytes"/> wrote. The glyphs come without their masks.</summary>
        /// <exception cref="ContentFormatException">It did not write this.</exception>
        public static FrontEndFont FromBytes(byte[] bytes)
        {
            try
            {
                BJObject root = new BJReader(bytes, ContentLimits.For(ContentTrust.Official)).ReadValue().AsObject();
                BJArray sheetList = root["sheets"].AsArray();
                var sheets = new List<GlyphSheet>(sheetList.Count);
                for (int i = 0; i < sheetList.Count; i++)
                {
                    sheets.Add(ReadSheet(sheetList[i].AsObject()));
                }

                BJArray roleList = root["roles"].AsArray();
                var roles = new List<ColourRamp>(roleList.Count);
                for (int i = 0; i < roleList.Count; i++)
                {
                    BJObject role = roleList[i].AsObject();
                    byte[] face = role["face"].AsBinary().ToArray();
                    byte[] outline = role["outline"].AsBinary().ToArray();
                    roles.Add(new ColourRamp(role["name"].AsString(), new ImageData(1, face.Length / 4, face), (outline[0], outline[1], outline[2])));
                }

                return new FrontEndFont(root["family"].AsString(), sheets, roles);
            }
            catch (Exception e) when (e is BJFormatException || e is InvalidOperationException || e is KeyNotFoundException || e is ArgumentException
                || e is IndexOutOfRangeException)
            {
                throw new ContentFormatException(string.Empty, "not a font: " + e.Message, e);
            }
        }

        private static void WriteSheet(BJWriter writer, GlyphSheet sheet)
        {
            GlyphSet set = sheet.Set;
            writer.BeginObject(6);
            writer.Write("name", sheet.Name);
            writer.Write("lineHeight", set.LineHeight);
            writer.Write("ascent", set.Ascent);
            writer.Write("capLine", set.CapLine);
            writer.BeginArray("glyphs", set.Glyphs.Count * GlyphNumbers);
            for (int i = 0; i < set.Glyphs.Count; i++)
            {
                GlyphBitmap g = set.Glyphs[i];
                writer.Write((int)g.Unicode);
                writer.Write(g.Advance);
                writer.Write(g.BearingX);
                writer.Write(g.BearingY);
                writer.Write(g.Width);
                writer.Write(g.Height);
                writer.Write(sheet.Places[i].X);
                writer.Write(sheet.Places[i].Y);
            }

            writer.EndArray();
            writer.WriteBinary("pixels", sheet.Pixels);
            writer.EndObject();
        }

        private static GlyphSheet ReadSheet(BJObject sheet)
        {
            BJArray numbers = sheet["glyphs"].AsArray();
            var glyphs = new List<GlyphBitmap>(numbers.Count / GlyphNumbers);
            var places = new (int X, int Y)[numbers.Count / GlyphNumbers];
            for (int i = 0; i < places.Length; i++)
            {
                glyphs.Add(new GlyphBitmap((char)Number(i, 0), Number(i, 1), Number(i, 2), Number(i, 3), Number(i, 4), Number(i, 5), Array.Empty<bool>()));
                places[i] = (Number(i, 6), Number(i, 7));
            }

            byte[] pixels = sheet["pixels"].AsBinary().ToArray();
            return new GlyphSheet(sheet["name"].AsString(),
                new GlyphSet(sheet["lineHeight"].AsInt32(), sheet["ascent"].AsInt32(), sheet["capLine"].AsInt32(), glyphs),
                places, pixels.Length / GlyphSheet.Width, pixels);

            int Number(int glyph, int at) => numbers[(glyph * GlyphNumbers) + at].AsInt32();
        }
    }
}
