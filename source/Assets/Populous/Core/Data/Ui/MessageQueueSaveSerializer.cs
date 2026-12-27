using System;
using BinJson2;
using Populous.Data.Content;

namespace Populous.Data.Ui
{
    /// <summary>
    /// <see cref="MessageQueueSave"/> ⇄ BinJson2 DOM ⇄ the player's binary file part (kind "PMQS", format
    /// <c>populous.save.messages</c>, version 1; plan F13.11.7a). Player data: read as untrusted.
    /// </summary>
    public static class MessageQueueSaveSerializer
    {
        /// <summary>Version written by this build.</summary>
        public const int FormatVersion = 1;

        /// <summary>Format name.</summary>
        public const string Format = "populous.save.messages";

        /// <summary>FourCC of the file part.</summary>
        public static readonly BJFourCC Kind = new BJFourCC("PMQS");

        /// <summary>Most messages read (more is a broken file).</summary>
        public const int MaxMessages = 4096;

        // Most tribes (TribeId.MaxTribes; Data does not see Core.Identity here).
        private const int MaxTribe = 8;

        private static readonly string[] RootKeys = { ContentDocument.FormatKey, ContentDocument.VersionKey, "next", "messages", "cooldowns", "watched", "tribes" };

        private static readonly string[] TribeKeys = { "tribe", "queue" };

        private static readonly string[] EntryKeys =
        {
            "serial", "kind", "flags", "zoomed", "age", "lifetime", "textId", "text", "x", "z", "return", "spell", "tribe", "args",
        };

        private static readonly string[] ReturnKeys = { "x", "z", "angle" };
        private static readonly string[] CooldownKeys = { "x", "z", "left" };

        /// <summary>The DOM of <paramref name="value"/>.</summary>
        public static BJObject ToDom(MessageQueueSave value)
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            BJObject root = ContentDocument.NewRoot(Format, FormatVersion);
            root.Add("next", value.NextSerial);
            var messages = new BJArray(value.Messages.Count);
            foreach (MessageQueueSave.Entry e in value.Messages)
            {
                var dom = new BJObject();
                dom.Add("serial", e.Serial);
                dom.Add("kind", e.Kind ?? string.Empty);
                dom.Add("flags", e.Flags);
                dom.Add("zoomed", e.Zoomed);
                dom.Add("age", e.Age);
                dom.Add("lifetime", e.Lifetime);
                dom.Add("textId", e.TextId);
                if (e.Text != null)
                {
                    dom.Add("text", e.Text);
                }

                dom.Add("x", e.X);
                dom.Add("z", e.Z);
                if (e.HasReturn)
                {
                    var back = new BJObject();
                    back.Add("x", e.ReturnX);
                    back.Add("z", e.ReturnZ);
                    back.Add("angle", e.ReturnAngle);
                    dom.Add("return", back);
                }

                dom.Add("spell", e.Spell);
                dom.Add("tribe", e.Tribe);
                if (e.Args != null)
                {
                    var args = new BJArray(e.Args.Length);
                    foreach (string a in e.Args)
                    {
                        args.Add(a ?? string.Empty);
                    }

                    dom.Add("args", args);
                }

                messages.Add(dom);
            }

            root.Add("messages", messages);
            var cooldowns = new BJArray(value.Cooldowns.Count);
            foreach (MessageQueueSave.CooldownEntry c in value.Cooldowns)
            {
                var dom = new BJObject();
                dom.Add("x", c.X);
                dom.Add("z", c.Z);
                dom.Add("left", c.Left);
                cooldowns.Add(dom);
            }

            root.Add("cooldowns", cooldowns);
            if (value.Watched != 0 || value.Tribes.Count > 0)
            {
                // F19.7 Q13: a watched all-AI match's other tribes, each a whole queue document.
                root.Add("watched", value.Watched);
                var tribes = new BJArray(value.Tribes.Count);
                foreach (MessageQueueSave.TribeQueue t in value.Tribes)
                {
                    if (t.Queue == null || t.Queue.Tribes.Count > 0)
                    {
                        throw new ArgumentException("a tribe's queue must be set and hold no tribes of its own", nameof(value));
                    }

                    var dom = new BJObject();
                    dom.Add("tribe", t.Tribe);
                    dom.Add("queue", ToDom(t.Queue));
                    tribes.Add(dom);
                }

                root.Add("tribes", tribes);
            }

            return root;
        }

        /// <summary>Reads a saved queue.</summary>
        /// <exception cref="ContentFormatException">A field is missing, unknown or out of range.</exception>
        public static MessageQueueSave FromDom(BJObject root, ContentTrust trust)
        {
            if (root == null)
            {
                throw new ArgumentNullException(nameof(root));
            }

            ContentDocument.ReadVersion(root, Format, FormatVersion);
            DomFields.CheckKeys(root, string.Empty, trust, RootKeys);
            var value = new MessageQueueSave { NextSerial = DomFields.RequiredInt(root, "next", string.Empty, 1, int.MaxValue) };
            BJArray messages = DomFields.RequiredArray(root, "messages", string.Empty);
            if (messages.Count > MaxMessages)
            {
                throw new ContentFormatException("messages", "more than " + MaxMessages + " messages");
            }

            for (int i = 0; i < messages.Count; i++)
            {
                string path = DomFields.Index("messages", i);
                BJObject dom = DomFields.AsObject(messages[i], path);
                DomFields.CheckKeys(dom, path, trust, EntryKeys);
                var e = new MessageQueueSave.Entry
                {
                    Serial = DomFields.RequiredInt(dom, "serial", path, 1, int.MaxValue),
                    Kind = DomFields.RequiredString(dom, "kind", path),
                    Flags = DomFields.OptionalInt(dom, "flags", path, 0),
                    Zoomed = DomFields.OptionalBool(dom, "zoomed", path, false),
                    Age = DomFields.OptionalInt(dom, "age", path, 0, 0, int.MaxValue),
                    Lifetime = DomFields.OptionalInt(dom, "lifetime", path, 0, 0, int.MaxValue),
                    TextId = DomFields.OptionalInt(dom, "textId", path, -1),
                    Text = DomFields.OptionalString(dom, "text", path, null),
                    X = DomFields.OptionalInt(dom, "x", path, 0),
                    Z = DomFields.OptionalInt(dom, "z", path, 0),
                    Spell = DomFields.OptionalInt(dom, "spell", path, -1),
                    Tribe = DomFields.OptionalInt(dom, "tribe", path, 0, 0, 255),
                };
                BJObject back = DomFields.OptionalObject(dom, "return", path);
                if (back != null)
                {
                    string backPath = DomFields.Path(path, "return");
                    DomFields.CheckKeys(back, backPath, trust, ReturnKeys);
                    e.HasReturn = true;
                    e.ReturnX = DomFields.RequiredInt(back, "x", backPath);
                    e.ReturnZ = DomFields.RequiredInt(back, "z", backPath);
                    e.ReturnAngle = DomFields.OptionalInt(back, "angle", backPath, 0, 0, 2047);
                }

                BJArray args = DomFields.OptionalArray(dom, "args", path);
                if (args != null)
                {
                    string argsPath = DomFields.Path(path, "args");
                    e.Args = new string[args.Count];
                    for (int a = 0; a < args.Count; a++)
                    {
                        e.Args[a] = DomFields.AsString(args[a], DomFields.Index(argsPath, a));
                    }
                }

                value.Messages.Add(e);
            }

            BJArray cooldowns = DomFields.OptionalArray(root, "cooldowns", string.Empty);
            for (int i = 0; cooldowns != null && i < cooldowns.Count; i++)
            {
                string path = DomFields.Index("cooldowns", i);
                BJObject dom = DomFields.AsObject(cooldowns[i], path);
                DomFields.CheckKeys(dom, path, trust, CooldownKeys);
                value.Cooldowns.Add(new MessageQueueSave.CooldownEntry
                {
                    X = DomFields.RequiredInt(dom, "x", path),
                    Z = DomFields.RequiredInt(dom, "z", path),
                    Left = DomFields.RequiredInt(dom, "left", path, 0, int.MaxValue),
                });
            }

            value.Watched = DomFields.OptionalInt(root, "watched", string.Empty, 0, 0, MaxTribe);
            BJArray tribes = DomFields.OptionalArray(root, "tribes", string.Empty);
            for (int i = 0; tribes != null && i < tribes.Count; i++)
            {
                string path = DomFields.Index("tribes", i);
                BJObject dom = DomFields.AsObject(tribes[i], path);
                DomFields.CheckKeys(dom, path, trust, TribeKeys);
                int tribe = DomFields.RequiredInt(dom, "tribe", path, 1, MaxTribe);
                BJObject queue = DomFields.OptionalObject(dom, "queue", path)
                    ?? throw new ContentFormatException(DomFields.Path(path, "queue"), "missing");
                if (queue.ContainsKey("tribes"))
                {
                    throw new ContentFormatException(DomFields.Path(path, "queue"), "a tribe's queue holds no tribes");
                }

                value.Tribes.Add(new MessageQueueSave.TribeQueue { Tribe = tribe, Queue = FromDom(queue, trust) });
            }

            return value;
        }

        /// <summary>The binary part.</summary>
        public static byte[] ToBinary(MessageQueueSave value) => ContentContainer.Encode(ToDom(value), Kind, FormatVersion);

        /// <summary>Reads a binary part (untrusted: player data).</summary>
        public static MessageQueueSave FromBinary(ReadOnlySpan<byte> file) =>
            FromDom(ContentContainer.Decode(file, Kind, ContentTrust.Untrusted), ContentTrust.Untrusted);
    }
}
