using System;
using System.Collections.Generic;
using BinJson2;
using Populous.Data.Content;

namespace Populous.Data.Ui
{
    /// <summary>
    /// <see cref="Credits"/> ⇄ BinJson2 DOM ⇄ indented JSON (<c>Content/Ui/credits.json</c>) or the baked <c>.bjson</c>.
    /// Format <c>populous.ui.credits</c> (kind "PUCR"), version 1: <c>lines</c> = [{ style, key | text }] or
    /// [{ style: "blank", count }], top to bottom.
    /// </summary>
    public static class CreditsSerializer
    {
        /// <summary>Version written by this build.</summary>
        public const int FormatVersion = 1;

        /// <summary>Format name.</summary>
        public const string Format = "populous.ui.credits";

        /// <summary>Most empty lines one blank line stands for.</summary>
        public const int MaxBlank = 64;

        /// <summary>FourCC of the baked file.</summary>
        public static readonly BJFourCC Kind = new BJFourCC("PUCR");

        private static readonly string[] RootKeys = { ContentDocument.FormatKey, ContentDocument.VersionKey, "lines" };
        private static readonly string[] LineKeys = { "style", "key", "text", "count" };
        private static readonly string[] Styles = { "heading", "subheading", "section", "role", "name", "blank" };

        /// <summary>The JSON name of <paramref name="style"/>.</summary>
        public static string NameOf(CreditsLineStyle style) => Styles[(int)style];

        /// <summary>The style named <paramref name="name"/>; false when unknown.</summary>
        public static bool TryStyle(string name, out CreditsLineStyle style)
        {
            int i = name != null ? Array.IndexOf(Styles, name) : -1;
            style = i >= 0 ? (CreditsLineStyle)i : CreditsLineStyle.Name;
            return i >= 0;
        }

        /// <summary>The DOM of <paramref name="value"/>.</summary>
        public static BJObject ToDom(Credits value)
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            BJObject root = ContentDocument.NewRoot(Format, FormatVersion);
            var lines = new BJArray(value.Lines.Count);
            foreach (CreditsLine line in value.Lines)
            {
                var dom = new BJObject();
                dom.Add("style", Styles[(int)line.Style]);
                if (line.Style == CreditsLineStyle.Blank)
                {
                    if (line.Count != 1)
                    {
                        dom.Add("count", line.Count);
                    }
                }
                else if (line.Key != null)
                {
                    dom.Add("key", line.Key);
                }
                else
                {
                    dom.Add("text", line.Text ?? string.Empty);
                }

                lines.Add(dom);
            }

            root.Add("lines", lines);
            return root;
        }

        /// <summary>Reads the credits.</summary>
        /// <exception cref="ContentFormatException">A field is missing, unknown or out of range.</exception>
        public static Credits FromDom(BJObject root, ContentTrust trust)
        {
            if (root == null)
            {
                throw new ArgumentNullException(nameof(root));
            }

            ContentDocument.ReadVersion(root, Format, FormatVersion);
            DomFields.CheckKeys(root, string.Empty, trust, RootKeys);
            BJArray array = DomFields.RequiredArray(root, "lines", string.Empty);
            var lines = new List<CreditsLine>(array.Count);
            for (int i = 0; i < array.Count; i++)
            {
                string path = DomFields.Index("lines", i);
                BJObject dom = DomFields.AsObject(array[i], path);
                DomFields.CheckKeys(dom, path, trust, LineKeys);
                string name = DomFields.RequiredString(dom, "style", path);
                int style = Array.IndexOf(Styles, name);
                if (style < 0)
                {
                    throw new ContentFormatException(DomFields.Path(path, "style"), "expected one of " + string.Join(", ", Styles));
                }

                string key = DomFields.OptionalString(dom, "key", path, null);
                string text = DomFields.OptionalString(dom, "text", path, null);
                if ((CreditsLineStyle)style == CreditsLineStyle.Blank)
                {
                    if (key != null || text != null)
                    {
                        throw new ContentFormatException(path, "a blank line has no key or text");
                    }

                    lines.Add(new CreditsLine(CreditsLineStyle.Blank, null, null, DomFields.OptionalInt(dom, "count", path, 1, 1, MaxBlank)));
                    continue;
                }

                if ((key == null) == (text == null))
                {
                    throw new ContentFormatException(path, "expected a key or a text");
                }

                if (DomFields.OptionalInt(dom, "count", path, 1) != 1)
                {
                    throw new ContentFormatException(DomFields.Path(path, "count"), "only a blank line has a count");
                }

                lines.Add(new CreditsLine((CreditsLineStyle)style, key, text));
            }

            return new Credits(lines);
        }

        /// <summary>Indented JSON.</summary>
        public static string ToJson(Credits value) => ContentJson.Write(ToDom(value));

        /// <summary>Reads credits from JSON.</summary>
        public static Credits FromJson(string json, ContentTrust trust) => FromDom(ContentJson.Read(json, trust), trust);

        /// <summary>The baked file.</summary>
        public static byte[] ToBinary(Credits value) => ContentContainer.Encode(ToDom(value), Kind, FormatVersion);

        /// <summary>Reads baked credits.</summary>
        public static Credits FromBinary(ReadOnlySpan<byte> file, ContentTrust trust) =>
            FromDom(ContentContainer.Decode(file, Kind, trust), trust);
    }
}
