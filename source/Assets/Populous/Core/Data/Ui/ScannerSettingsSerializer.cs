using System;
using System.Collections.Generic;
using System.Globalization;
using BinJson2;
using Populous.Data.Content;

namespace Populous.Data.Ui
{
    /// <summary>
    /// <see cref="ScannerSettings"/> ⇄ BinJson2 DOM ⇄ indented JSON (<c>Content/Ui/scanner.json</c>) or the baked <c>.bjson</c>.
    /// Format <c>populous.ui.scanner</c> (kind "PUIS"), version 1 (plan F13.5).
    /// </summary>
    public static class ScannerSettingsSerializer
    {
        /// <summary>Version written by this build.</summary>
        public const int FormatVersion = 1;

        /// <summary>Format name.</summary>
        public const string Format = "populous.ui.scanner";

        /// <summary>FourCC of the baked file.</summary>
        public static readonly BJFourCC Kind = new BJFourCC("PUIS");

        private static readonly string[] RootKeys =
        {
            ContentDocument.FormatKey, ContentDocument.VersionKey, "texture", "zoom", "maskRadius", "circle", "arrow", "blinkMask", "showHidden",
            "dots", "fight", "tribes",
        };

        private static readonly string[] CircleKeys = { "plus", "colour" };
        private static readonly string[] ArrowKeys = { "tip", "spread", "colour" };
        private static readonly string[] HiddenKeys = { "people", "buildings" };
        private static readonly string[] DotKeys = { "kind", "size", "colour", "round", "outline", "outlineColour" };
        private static readonly string[] FightKeys = { "sprite", "scale" };
        private static readonly string[] KindNames = { "wild", "person", "shaman", "building", "discovery" };

        /// <summary>The DOM of <paramref name="value"/>.</summary>
        public static BJObject ToDom(ScannerSettings value)
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            BJObject root = ContentDocument.NewRoot(Format, FormatVersion);
            root.Add("texture", value.TextureSide);
            root.Add("zoom", value.ZoomPermille);
            root.Add("maskRadius", value.MaskRadius);
            var circle = new BJObject();
            circle.Add("plus", value.CirclePlus);
            circle.Add("colour", value.CircleColour.ToString());
            root.Add("circle", circle);
            var arrow = new BJObject();
            arrow.Add("tip", value.ArrowTip);
            arrow.Add("spread", value.ArrowSpread);
            arrow.Add("colour", value.ArrowColour.ToString());
            root.Add("arrow", arrow);
            root.Add("blinkMask", value.BlinkMask);
            var hidden = new BJObject();
            hidden.Add("people", value.ShowHiddenPeople);
            hidden.Add("buildings", value.ShowHiddenBuildings);
            root.Add("showHidden", hidden);
            var dots = new BJArray(value.Dots.Count);
            foreach (ScannerDotStyle d in value.Dots)
            {
                var dom = new BJObject();
                dom.Add("kind", KindNames[(int)d.Kind]);
                dom.Add("size", d.Size);
                dom.Add("colour", d.Colour.ToString());
                if (d.Round)
                {
                    dom.Add("round", true);
                }

                if (d.Outline > 0)
                {
                    dom.Add("outline", d.Outline);
                    dom.Add("outlineColour", d.OutlineColour.ToString());
                }

                dots.Add(dom);
            }

            root.Add("dots", dots);
            var fight = new BJObject();
            fight.Add("sprite", value.FightSprite);
            fight.Add("scale", value.FightPermille);
            root.Add("fight", fight);
            var tribes = new BJArray(value.TribeCount);
            for (int t = 0; t < value.TribeCount; t++)
            {
                var row = new BJArray(ScannerSettings.TribeSlots);
                for (int s = 0; s < ScannerSettings.TribeSlots; s++)
                {
                    row.Add(value.TribeColour(t, s));
                }

                tribes.Add(row);
            }

            root.Add("tribes", tribes);
            return root;
        }

        /// <summary>Reads settings.</summary>
        /// <exception cref="ContentFormatException">A field is missing or out of range.</exception>
        public static ScannerSettings FromDom(BJObject root, ContentTrust trust)
        {
            if (root == null)
            {
                throw new ArgumentNullException(nameof(root));
            }

            ContentDocument.ReadVersion(root, Format, FormatVersion);
            DomFields.CheckKeys(root, string.Empty, trust, RootKeys);
            int side = DomFields.RequiredInt(root, "texture", string.Empty, 64, 1024);
            if ((side & (side - 1)) != 0)
            {
                throw new ContentFormatException("texture", "expected a power of two");
            }

            BJObject circle = DomFields.RequiredObject(root, "circle", string.Empty);
            DomFields.CheckKeys(circle, "circle", trust, CircleKeys);
            BJObject arrow = DomFields.RequiredObject(root, "arrow", string.Empty);
            DomFields.CheckKeys(arrow, "arrow", trust, ArrowKeys);
            BJObject hidden = DomFields.OptionalObject(root, "showHidden", string.Empty);
            if (hidden != null)
            {
                DomFields.CheckKeys(hidden, "showHidden", trust, HiddenKeys);
            }

            BJArray dotArray = DomFields.RequiredArray(root, "dots", string.Empty);
            var dots = new ScannerDotStyle[dotArray.Count];
            for (int i = 0; i < dots.Length; i++)
            {
                string path = DomFields.Index("dots", i);
                BJObject dom = DomFields.AsObject(dotArray[i], path);
                DomFields.CheckKeys(dom, path, trust, DotKeys);
                string kindName = DomFields.RequiredString(dom, "kind", path);
                int kind = Array.IndexOf(KindNames, kindName);
                if (kind < 0)
                {
                    throw new ContentFormatException(DomFields.Path(path, "kind"), "unknown dot kind \"" + kindName + "\"");
                }

                for (int j = 0; j < i; j++)
                {
                    if ((int)dots[j].Kind == kind)
                    {
                        throw new ContentFormatException(DomFields.Path(path, "kind"), "dot kind \"" + kindName + "\" given twice");
                    }
                }

                int outline = DomFields.OptionalInt(dom, "outline", path, 0, 0, 8);
                bool tribeless = kind == (int)ScannerDotKind.Wild || kind == (int)ScannerDotKind.Discovery;
                ScannerColour fill = ColourOf(DomFields.RequiredString(dom, "colour", path), DomFields.Path(path, "colour"), !tribeless);
                ScannerColour ring = outline > 0
                    ? ColourOf(DomFields.RequiredString(dom, "outlineColour", path), DomFields.Path(path, "outlineColour"), !tribeless)
                    : default;
                dots[i] = new ScannerDotStyle((ScannerDotKind)kind, DomFields.RequiredInt(dom, "size", path, 1, 31), fill,
                    DomFields.OptionalBool(dom, "round", path, false), outline, ring);
            }

            BJObject fight = DomFields.RequiredObject(root, "fight", string.Empty);
            DomFields.CheckKeys(fight, "fight", trust, FightKeys);
            BJArray tribeArray = DomFields.RequiredArray(root, "tribes", string.Empty);
            if (tribeArray.Count < 1 || tribeArray.Count > 8)
            {
                throw new ContentFormatException("tribes", "expected 1 … 8 tribes");
            }

            var tribes = new List<byte>(tribeArray.Count * ScannerSettings.TribeSlots);
            for (int t = 0; t < tribeArray.Count; t++)
            {
                string path = DomFields.Index("tribes", t);
                BJArray row = DomFields.AsArray(tribeArray[t], path);
                if (row.Count != ScannerSettings.TribeSlots)
                {
                    throw new ContentFormatException(path, "expected " + ScannerSettings.TribeSlots + " palette indices (circle, person, building)");
                }

                for (int s = 0; s < row.Count; s++)
                {
                    tribes.Add((byte)DomFields.InRange(DomFields.AsInt(row[s], DomFields.Index(path, s)), 0, 255, DomFields.Index(path, s)));
                }
            }

            return new ScannerSettings(side, DomFields.RequiredInt(root, "zoom", string.Empty, 250, 4000),
                DomFields.RequiredInt(root, "maskRadius", string.Empty, 4, 320), DomFields.OptionalInt(circle, "plus", "circle", 2, 0, 64),
                DomFields.OptionalInt(arrow, "tip", "arrow", 4, 0, 64), DomFields.OptionalInt(arrow, "spread", "arrow", 80, 0, 512),
                DomFields.OptionalInt(root, "blinkMask", string.Empty, 4, 0, 1 << 16),
                hidden != null && DomFields.OptionalBool(hidden, "people", "showHidden", false),
                hidden != null && DomFields.OptionalBool(hidden, "buildings", "showHidden", false), dots,
                DomFields.RequiredString(fight, "sprite", "fight"), DomFields.OptionalInt(fight, "scale", "fight", 1000, 100, 8000),
                ColourOf(DomFields.RequiredString(circle, "colour", "circle"), "circle.colour"),
                ColourOf(DomFields.RequiredString(arrow, "colour", "arrow"), "arrow.colour", false), tribes);
        }

        /// <summary>Indented JSON.</summary>
        public static string ToJson(ScannerSettings value) => ContentJson.Write(ToDom(value));

        /// <summary>Reads settings from JSON.</summary>
        public static ScannerSettings FromJson(string json, ContentTrust trust) => FromDom(ContentJson.Read(json, trust), trust);

        /// <summary>The baked file.</summary>
        public static byte[] ToBinary(ScannerSettings value) => ContentContainer.Encode(ToDom(value), Kind, FormatVersion);

        /// <summary>Reads baked settings.</summary>
        public static ScannerSettings FromBinary(ReadOnlySpan<byte> file, ContentTrust trust) =>
            FromDom(ContentContainer.Decode(file, Kind, trust), trust);

        /// <summary>Parses <c>"#rrggbb"</c>, <c>"pal:n"</c> (0 … 255) or <c>"tribe:n"</c> (0 … 2).</summary>
        /// <exception cref="ContentFormatException">Anything else.</exception>
        public static ScannerColour ColourOf(string text, string path) => ColourOf(text, path, true);

        /// <summary>
        /// As <see cref="ColourOf(string, string)"/>; without <paramref name="tribeAllowed"/> a <c>tribe:n</c> colour is refused (what
        /// it colours has no tribe: the arrow, wild people, discoveries).
        /// </summary>
        public static ScannerColour ColourOf(string text, string path, bool tribeAllowed)
        {
            if (!tribeAllowed && text != null && text.StartsWith("tribe:", StringComparison.Ordinal))
            {
                throw new ContentFormatException(path, "a tribe colour here has no tribe: expected \"#rrggbb\" or \"pal:0 … 255\"");
            }

            if (text != null && text.Length == 7 && text[0] == '#'
                && int.TryParse(text.Substring(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int rgb))
            {
                return ScannerColour.Rgb(rgb);
            }

            if (text != null && text.StartsWith("pal:", StringComparison.Ordinal)
                && int.TryParse(text.Substring(4), NumberStyles.None, CultureInfo.InvariantCulture, out int index) && index <= 255)
            {
                return ScannerColour.Palette(index);
            }

            if (text != null && text.StartsWith("tribe:", StringComparison.Ordinal)
                && int.TryParse(text.Substring(6), NumberStyles.None, CultureInfo.InvariantCulture, out int slot) && slot < ScannerSettings.TribeSlots)
            {
                return ScannerColour.Tribe(slot);
            }

            throw new ContentFormatException(path, "expected \"#rrggbb\", \"pal:0 … 255\" or \"tribe:0 … 2\"");
        }
    }
}
