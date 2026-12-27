using System;
using System.Collections.Generic;
using BinJson2;
using Populous.Data.Appearance;
using Populous.Data.Content;

namespace Populous.Data.Ui
{
    /// <summary>
    /// <see cref="TextStyles"/> ⇄ BinJson2 DOM ⇄ indented JSON (<c>Content/Ui/textStyles.json</c>) or the baked <c>.bjson</c>.
    /// Format <c>populous.ui.textStyles</c> (kind "PUTS"), version 1 (plan F13.11.6): <c>colours</c> = [{ name, colour "#RRGGBB" }].
    /// </summary>
    public static class TextStylesSerializer
    {
        /// <summary>Version written by this build.</summary>
        public const int FormatVersion = 1;

        /// <summary>Format name.</summary>
        public const string Format = "populous.ui.textStyles";

        /// <summary>FourCC of the baked file.</summary>
        public static readonly BJFourCC Kind = new BJFourCC("PUTS");

        private static readonly string[] RootKeys = { ContentDocument.FormatKey, ContentDocument.VersionKey, "colours" };
        private static readonly string[] ColourKeys = { "name", "colour" };

        /// <summary>The DOM of <paramref name="value"/>.</summary>
        public static BJObject ToDom(TextStyles value)
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            BJObject root = ContentDocument.NewRoot(Format, FormatVersion);
            var colours = new BJArray(value.Colours.Count);
            foreach ((string name, uint rgb) in value.Colours)
            {
                var dom = new BJObject();
                dom.Add("name", name);
                dom.Add("colour", AppearanceSerializer.ColourText(rgb));
                colours.Add(dom);
            }

            root.Add("colours", colours);
            return root;
        }

        /// <summary>Reads the styles.</summary>
        /// <exception cref="ContentFormatException">A field is missing, unknown or out of range.</exception>
        public static TextStyles FromDom(BJObject root, ContentTrust trust)
        {
            if (root == null)
            {
                throw new ArgumentNullException(nameof(root));
            }

            ContentDocument.ReadVersion(root, Format, FormatVersion);
            DomFields.CheckKeys(root, string.Empty, trust, RootKeys);
            BJArray array = DomFields.RequiredArray(root, "colours", string.Empty);
            var colours = new List<(string, uint)>(array.Count);
            for (int i = 0; i < array.Count; i++)
            {
                string path = DomFields.Index("colours", i);
                BJObject dom = DomFields.AsObject(array[i], path);
                DomFields.CheckKeys(dom, path, trust, ColourKeys);
                string name = DomFields.RequiredString(dom, "name", path);
                if (name.Length == 0 || name.IndexOfAny(new[] { '<', '>', '=', ' ' }) >= 0)
                {
                    throw new ContentFormatException(DomFields.Path(path, "name"), "expected a name without spaces, '<', '>' or '='");
                }

                colours.Add((name, AppearanceSerializer.ParseColour(DomFields.RequiredString(dom, "colour", path), DomFields.Path(path, "colour"))));
            }

            return new TextStyles(colours);
        }

        /// <summary>Indented JSON.</summary>
        public static string ToJson(TextStyles value) => ContentJson.Write(ToDom(value));

        /// <summary>Reads styles from JSON.</summary>
        public static TextStyles FromJson(string json, ContentTrust trust) => FromDom(ContentJson.Read(json, trust), trust);

        /// <summary>The baked file.</summary>
        public static byte[] ToBinary(TextStyles value) => ContentContainer.Encode(ToDom(value), Kind, FormatVersion);

        /// <summary>Reads baked styles.</summary>
        public static TextStyles FromBinary(ReadOnlySpan<byte> file, ContentTrust trust) =>
            FromDom(ContentContainer.Decode(file, Kind, trust), trust);
    }
}
