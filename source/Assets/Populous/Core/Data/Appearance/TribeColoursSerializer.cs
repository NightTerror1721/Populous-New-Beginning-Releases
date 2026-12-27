using System;
using BinJson2;
using Populous.Data.Content;

namespace Populous.Data.Appearance
{
    /// <summary>
    /// <see cref="TribeColours"/> ⇄ BinJson2 DOM ⇄ indented JSON (<c>Content/Appearance/colours.json</c>, mods) or the baked
    /// <c>.bjson</c> (kind "PACO"). Format <c>populous.appearance.colours</c>, version 1:
    /// <c>{ "colours": [ { "id", "name", "ramp": ["#RRGGBB" × 8] } ] }</c>. Plan F19.4.
    /// </summary>
    public static class TribeColoursSerializer
    {
        /// <summary>Format name.</summary>
        public const string FormatName = "populous.appearance.colours";

        /// <summary>Layout version written by this build.</summary>
        public const int FormatVersion = 1;

        /// <summary>FourCC of the baked file.</summary>
        public static readonly BJFourCC BinaryKind = new BJFourCC("PACO");

        private static readonly string[] RootKeys = { ContentDocument.FormatKey, ContentDocument.VersionKey, "colours" };
        private static readonly string[] ColourKeys = { "id", "name", "ramp" };

        /// <summary>The DOM.</summary>
        public static BJObject ToDom(TribeColours value)
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            BJObject root = ContentDocument.NewRoot(FormatName, FormatVersion);
            var colours = new BJArray(value.Count);
            for (int i = 0; i < value.Count; i++)
            {
                TribeColourDefinition colour = value[i];
                var dom = new BJObject();
                dom.Add("id", colour.Id);
                dom.Add("name", colour.NameKey);
                var ramp = new BJArray(TribeColourDefinition.Shades);
                for (int k = 0; k < TribeColourDefinition.Shades; k++)
                {
                    ramp.Add(AppearanceSerializer.ColourText(colour.Shade(k)));
                }

                dom.Add("ramp", ramp);
                colours.Add(dom);
            }

            root.Add("colours", colours);
            return root;
        }

        /// <summary>Reads the colours from their DOM.</summary>
        /// <exception cref="ContentFormatException">Anything invalid; the path names the field.</exception>
        public static TribeColours FromDom(BJObject root, ContentTrust trust)
        {
            if (root == null)
            {
                throw new ArgumentNullException(nameof(root));
            }

            ContentDocument.ReadVersion(root, FormatName, FormatVersion);
            DomFields.CheckKeys(root, string.Empty, trust, RootKeys);
            BJArray array = DomFields.RequiredArray(root, "colours", string.Empty);
            var colours = new TribeColourDefinition[array.Count];
            for (int i = 0; i < colours.Length; i++)
            {
                string path = DomFields.Index("colours", i);
                BJObject dom = DomFields.AsObject(array[i], path);
                DomFields.CheckKeys(dom, path, trust, ColourKeys);
                string id = DomFields.RequiredString(dom, "id", path);
                string name = DomFields.RequiredString(dom, "name", path);
                string rampPath = DomFields.Path(path, "ramp");
                BJArray rampDom = DomFields.RequiredArray(dom, "ramp", path);
                if (rampDom.Count != TribeColourDefinition.Shades)
                {
                    throw new ContentFormatException(rampPath, "a ramp has " + TribeColourDefinition.Shades + " shades, got " + rampDom.Count);
                }

                var ramp = new uint[TribeColourDefinition.Shades];
                for (int k = 0; k < ramp.Length; k++)
                {
                    string shadePath = DomFields.Index(rampPath, k);
                    ramp[k] = AppearanceSerializer.ParseColour(DomFields.AsString(rampDom[k], shadePath), shadePath);
                }

                colours[i] = Wrap(path, () => new TribeColourDefinition(id, name, ramp));
            }

            return Wrap("colours", () => new TribeColours(colours));
        }

        /// <summary>Indented JSON.</summary>
        public static string ToJson(TribeColours value) => ContentJson.Write(ToDom(value));

        /// <summary>Reads the colours from JSON.</summary>
        public static TribeColours FromJson(string json, ContentTrust trust) => FromDom(ContentJson.Read(json, trust), trust);

        /// <summary>The baked <c>.bjson</c> file.</summary>
        public static byte[] ToBinary(TribeColours value) => ContentContainer.Encode(ToDom(value), BinaryKind, FormatVersion);

        /// <summary>Reads the baked colours.</summary>
        public static TribeColours FromBinary(ReadOnlySpan<byte> file, ContentTrust trust) =>
            FromDom(ContentContainer.Decode(file, BinaryKind, trust), trust);

        private static T Wrap<T>(string path, Func<T> build)
        {
            try
            {
                return build();
            }
            catch (ArgumentException e)
            {
                throw new ContentFormatException(path, e.Message, e);
            }
        }
    }
}
