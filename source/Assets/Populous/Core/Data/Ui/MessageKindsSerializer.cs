using System;
using System.Collections.Generic;
using BinJson2;
using Populous.Data.Content;

namespace Populous.Data.Ui
{
    /// <summary>
    /// <see cref="MessageKinds"/> ⇄ BinJson2 DOM ⇄ JSON (<c>Content/Ui/messages.json</c>) or the baked <c>.bjson</c>. Format
    /// <c>populous.ui.messages</c> (kind "PUIM"), version 1 (plan F13.7).
    /// </summary>
    public static class MessageKindsSerializer
    {
        /// <summary>Version written by this build.</summary>
        public const int FormatVersion = 1;

        /// <summary>Format name.</summary>
        public const string Format = "populous.ui.messages";

        /// <summary>FourCC of the baked file.</summary>
        public static readonly BJFourCC Kind = new BJFourCC("PUIM");

        private static readonly string[] RootKeys = { ContentDocument.FormatKey, ContentDocument.VersionKey, "kinds" };

        private static readonly string[] KindKeys =
        {
            "id", "icon", "letter", "spellIcon", "tooltip", "tooltipPreview", "lifetime", "cap", "height", "fall", "fightGroup", "flags",
        };

        private static readonly string[] FallKeys = { "speed", "bounce" };

        private static readonly (string Name, MessageFlags Flag)[] FlagNames =
        {
            ("deletable", MessageFlags.Deletable), ("rightZooms", MessageFlags.RightZooms), ("lifetimeSettable", MessageFlags.LifetimeSettable),
            ("zoomKeeps", MessageFlags.ZoomKeeps), ("deleteOnClose", MessageFlags.DeleteOnClose), ("zoomOnClose", MessageFlags.ZoomOnClose),
            ("deleteAfterZoom", MessageFlags.DeleteAfterZoom), ("rightOpensText", MessageFlags.RightOpensText), ("leftZooms", MessageFlags.LeftZooms),
            ("shiftRightOpensText", MessageFlags.ShiftRightOpensText), ("deletedByShift", MessageFlags.DeletedByShift),
            ("openOnCreation", MessageFlags.OpenOnCreation), ("saveExitBox", MessageFlags.SaveExitBox),
        };

        /// <summary>The DOM of <paramref name="value"/>.</summary>
        public static BJObject ToDom(MessageKinds value)
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            BJObject root = ContentDocument.NewRoot(Format, FormatVersion);
            var kinds = new BJArray(value.Count);
            for (int i = 0; i < value.Count; i++)
            {
                MessageKindDef k = value[i];
                var dom = new BJObject();
                dom.Add("id", k.Id);
                switch (k.IconMode)
                {
                    case MessageIconMode.Sprite:
                        dom.Add("icon", k.Sprite ?? string.Empty);
                        break;
                    case MessageIconMode.SpellIcon:
                        dom.Add("spellIcon", true);
                        break;
                }

                if (k.Letter != '\0')
                {
                    dom.Add("letter", k.Letter.ToString());
                }

                dom.Add("tooltip", k.Tooltip);
                if (k.TooltipPreview)
                {
                    dom.Add("tooltipPreview", true);
                }

                if (k.PerSpell)
                {
                    dom.Add("lifetime", "perSpell");
                }
                else
                {
                    dom.Add("lifetime", k.Lifetime);
                }

                dom.Add("cap", k.Cap);
                dom.Add("height", k.Height);
                var fall = new BJObject();
                fall.Add("speed", k.Speed);
                fall.Add("bounce", k.Bounce);
                dom.Add("fall", fall);
                if (k.FightGroup != 0)
                {
                    dom.Add("fightGroup", k.FightGroup);
                }

                var flags = new BJArray();
                foreach ((string name, MessageFlags flag) in FlagNames)
                {
                    if ((k.Flags & flag) != 0)
                    {
                        flags.Add(name);
                    }
                }

                dom.Add("flags", flags);
                kinds.Add(dom);
            }

            root.Add("kinds", kinds);
            return root;
        }

        /// <summary>Reads the kinds.</summary>
        /// <exception cref="ContentFormatException">A field is missing or out of range.</exception>
        public static MessageKinds FromDom(BJObject root, ContentTrust trust)
        {
            if (root == null)
            {
                throw new ArgumentNullException(nameof(root));
            }

            ContentDocument.ReadVersion(root, Format, FormatVersion);
            DomFields.CheckKeys(root, string.Empty, trust, RootKeys);
            BJArray array = DomFields.RequiredArray(root, "kinds", string.Empty);
            var kinds = new List<MessageKindDef>(array.Count);
            var ids = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < array.Count; i++)
            {
                string path = DomFields.Index("kinds", i);
                BJObject dom = DomFields.AsObject(array[i], path);
                DomFields.CheckKeys(dom, path, trust, KindKeys);
                var k = new MessageKindDef { Id = DomFields.RequiredString(dom, "id", path) };
                if (!ids.Add(k.Id))
                {
                    throw new ContentFormatException(DomFields.Path(path, "id"), "\"" + k.Id + "\" twice");
                }

                string letter = DomFields.OptionalString(dom, "letter", path, null);
                if (letter != null && letter.Length != 1)
                {
                    throw new ContentFormatException(DomFields.Path(path, "letter"), "expected one character");
                }

                k.Letter = letter != null ? letter[0] : '\0';
                k.Sprite = DomFields.OptionalString(dom, "icon", path, null);
                k.IconMode = DomFields.OptionalBool(dom, "spellIcon", path, false) ? MessageIconMode.SpellIcon
                    : k.Sprite != null ? MessageIconMode.Sprite : MessageIconMode.Letter;
                if (k.IconMode == MessageIconMode.Letter && k.Letter == '\0')
                {
                    throw new ContentFormatException(path, "expected an icon, spellIcon or a letter");
                }

                k.Tooltip = DomFields.OptionalInt(dom, "tooltip", path, 0, 0, 65535);
                k.TooltipPreview = DomFields.OptionalBool(dom, "tooltipPreview", path, false);
                BJValue life = DomFields.Required(dom, "lifetime", path);
                if (life.Type == BJType.String && DomFields.AsString(life, DomFields.Path(path, "lifetime")) == "perSpell")
                {
                    k.PerSpell = true;
                }
                else
                {
                    k.Lifetime = DomFields.InRange(DomFields.AsInt(life, DomFields.Path(path, "lifetime")), 0, 1_000_000, DomFields.Path(path, "lifetime"));
                }

                k.Cap = DomFields.OptionalInt(dom, "cap", path, 0, 0, 32);
                k.Height = DomFields.OptionalInt(dom, "height", path, 24, 8, 128);
                BJObject fall = DomFields.OptionalObject(dom, "fall", path);
                if (fall != null)
                {
                    string fallPath = DomFields.Path(path, "fall");
                    DomFields.CheckKeys(fall, fallPath, trust, FallKeys);
                    k.Speed = DomFields.OptionalInt(fall, "speed", fallPath, 8, 0, 480);
                    k.Bounce = DomFields.OptionalInt(fall, "bounce", fallPath, 100, 0, 255);
                }

                k.FightGroup = DomFields.OptionalInt(dom, "fightGroup", path, 0, 0, 15);
                BJArray flags = DomFields.OptionalArray(dom, "flags", path);
                for (int f = 0; flags != null && f < flags.Count; f++)
                {
                    string flagPath = DomFields.Index(DomFields.Path(path, "flags"), f);
                    string name = DomFields.AsString(flags[f], flagPath);
                    int found = Array.FindIndex(FlagNames, n => n.Name == name);
                    if (found < 0)
                    {
                        throw new ContentFormatException(flagPath, "unknown flag \"" + name + "\"");
                    }

                    k.Flags |= FlagNames[found].Flag;
                }

                kinds.Add(k);
            }

            return new MessageKinds(kinds);
        }

        /// <summary>Indented JSON.</summary>
        public static string ToJson(MessageKinds value) => ContentJson.Write(ToDom(value));

        /// <summary>Reads JSON.</summary>
        public static MessageKinds FromJson(string json, ContentTrust trust) => FromDom(ContentJson.Read(json, trust), trust);

        /// <summary>The baked file.</summary>
        public static byte[] ToBinary(MessageKinds value) => ContentContainer.Encode(ToDom(value), Kind, FormatVersion);

        /// <summary>Reads the baked file.</summary>
        public static MessageKinds FromBinary(ReadOnlySpan<byte> file, ContentTrust trust) =>
            FromDom(ContentContainer.Decode(file, Kind, trust), trust);
    }
}
