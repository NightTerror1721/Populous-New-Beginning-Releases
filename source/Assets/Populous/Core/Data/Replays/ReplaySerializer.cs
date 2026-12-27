using System;
using System.Globalization;
using BinJson2;
using Populous.Data.Content;
using Populous.Data.Looks;

namespace Populous.Data.Replays
{
    /// <summary>
    /// <see cref="ReplayDocument"/> ⇄ BinJson2 DOM ⇄ binary container (kind "RPLY", version 2, the player's files) or
    /// JSON (debugging). Commands store the tick delta from the previous one (<c>dt</c>); seed and hashes are strings
    /// (decimal and 8-digit hex) so no reader loses precision. Version 2 (F6) adds the optional match option
    /// <c>selectionBoxMaxSideUnits</c>; a version 1 file reads without it. Version 3 (plan F19.4) adds <c>looks</c>, the
    /// 8 tribes' resolved looks (<c>{ "colour", "shaman", "buildingStyle" }</c>); older files read as the classic looks.
    /// Version 4 (plan F19.7 P15) adds the optional <c>spectating</c> (written only when true: an all-AI match watched) and
    /// <c>inlineLevel</c> (the level's own DOM, for a map that cannot be read back by its id).
    /// </summary>
    public static class ReplaySerializer
    {
        /// <summary>Format name in the header.</summary>
        public const string FormatName = "populous-replay";

        /// <summary>Layout version written by this build.</summary>
        public const int CurrentVersion = 4;

        /// <summary>FourCC of the container.</summary>
        public static readonly BJFourCC BinaryKind = new BJFourCC("RPLY");

        private static readonly string[] RootKeys =
        {
            ContentDocument.FormatKey, ContentDocument.VersionKey, "game", "level", "levelHash", "seed", "ticksPerSecond", "cheats",
            "selectionBoxMaxSideUnits", "looks", "skirmish", "spectating", "inlineLevel", "commandNames", "commands", "checkpointEvery", "checkpoints", "endTick", "finalHash",
        };

        private static readonly string[] LookKeys = { "colour", "shaman", "buildingStyle" };

        private static readonly string[] CommandKeys = { "dt", "k", "tribe", "src", "seq", "p", "b" };

        /// <summary>The DOM of a replay.</summary>
        public static BJObject ToDom(ReplayDocument replay)
        {
            if (replay == null)
            {
                throw new ArgumentNullException(nameof(replay));
            }

            BJObject root = ContentDocument.NewRoot(FormatName, CurrentVersion);
            WriteHeader(root, replay.Header);
            var names = new BJArray(replay.CommandNames.Count);
            for (int i = 0; i < replay.CommandNames.Count; i++)
            {
                names.Add(replay.CommandNames[i]);
            }

            root.Add("commandNames", names);

            var commands = new BJArray(replay.Commands.Count);
            long previous = 0;
            for (int i = 0; i < replay.Commands.Count; i++)
            {
                ReplayCommand command = replay.Commands[i];
                var dom = new BJObject();
                dom.Add("dt", command.Tick - previous);
                dom.Add("k", command.NameIndex);
                dom.Add("tribe", (int)command.Tribe);
                dom.Add("src", (int)command.Source);
                dom.Add("seq", (long)command.Sequence);
                var payload = new BJArray(4);
                payload.Add(command.A);
                payload.Add(command.B);
                payload.Add(command.C);
                payload.Add(command.D);
                dom.Add("p", payload);
                if (command.Blob != null)
                {
                    dom.Add("b", BJValue.FromBinary(command.Blob));
                }

                commands.Add(dom);
                previous = command.Tick;
            }

            root.Add("commands", commands);
            root.Add("checkpointEvery", replay.CheckpointEvery);
            var checkpoints = new BJArray(replay.Checkpoints.Count);
            for (int i = 0; i < replay.Checkpoints.Count; i++)
            {
                var pair = new BJArray(2);
                pair.Add(replay.Checkpoints[i].Tick);
                pair.Add(Hex(replay.Checkpoints[i].Hash));
                checkpoints.Add(pair);
            }

            root.Add("checkpoints", checkpoints);
            root.Add("endTick", replay.EndTick);
            root.Add("finalHash", Hex(replay.FinalHash));
            return root;
        }

        private static readonly string[] SetupKeys =
        {
            "game", "level", "levelHash", "seed", "ticksPerSecond", "cheats", "selectionBoxMaxSideUnits", "looks", "skirmish", "spectating", "inlineLevel",
        };

        /// <summary>
        /// The DOM of a match setup alone (no commands): the replay header's fields, which a save also carries (plan F17.3).
        /// </summary>
        public static BJObject HeaderToDom(ReplayHeader header)
        {
            if (header == null)
            {
                throw new ArgumentNullException(nameof(header));
            }

            var root = new BJObject();
            WriteHeader(root, header);
            return root;
        }

        /// <summary>Reads what <see cref="HeaderToDom"/> wrote.</summary>
        /// <exception cref="ContentFormatException">Anything invalid; the path names the field.</exception>
        public static ReplayHeader HeaderFromDom(BJObject root, ContentTrust trust)
        {
            if (root == null)
            {
                throw new ArgumentNullException(nameof(root));
            }

            DomFields.CheckKeys(root, string.Empty, trust, SetupKeys);
            return ReadHeader(root, trust);
        }

        private static void WriteHeader(BJObject root, ReplayHeader header)
        {
            root.Add("game", header.GameVersion);
            root.Add("level", header.LevelId);
            root.Add("levelHash", Hex(header.LevelHash));
            root.Add("seed", header.Seed.ToString(CultureInfo.InvariantCulture));
            root.Add("ticksPerSecond", header.TicksPerSecond);
            root.Add("cheats", header.CheatsAllowed);
            if (header.SelectionBoxMaxSideUnits.HasValue)
            {
                root.Add("selectionBoxMaxSideUnits", header.SelectionBoxMaxSideUnits.Value);
            }

            if (header.Looks != null)
            {
                var looks = new BJArray(Populous.Core.Identity.TribeId.MaxTribes);
                for (int i = 0; i < Populous.Core.Identity.TribeId.MaxTribes; i++)
                {
                    TribeLook look = header.Looks.Get(Populous.Core.Identity.TribeId.FromIndex(i));
                    var dom = new BJObject();
                    dom.Add("colour", look.ColourId);
                    dom.Add("shaman", look.ShamanDesign);
                    dom.Add("buildingStyle", look.BuildingStyle);
                    looks.Add(dom);
                }

                root.Add("looks", looks);
            }

            if (header.Skirmish != null)
            {
                root.Add("skirmish", Populous.Data.Skirmish.SkirmishSerializer.ToDom(header.Skirmish));
            }

            if (header.Spectating)
            {
                root.Add("spectating", true);
            }

            if (header.Level != null)
            {
                root.Add("inlineLevel", Populous.Data.Levels.LevelSerializer.ToDom(header.Level, ContentEncoding.Json));
            }
        }

        private static ReplayHeader ReadHeader(BJObject root, ContentTrust trust)
        {
            if (!root.TryGetBool("cheats", out bool cheats))
            {
                throw new ContentFormatException("cheats", "missing or not a boolean");
            }

            bool spectating = false;
            if (root.TryGetValue("spectating", out _) && !root.TryGetBool("spectating", out spectating))
            {
                throw new ContentFormatException("spectating", "not a boolean");
            }

            try
            {
                return new ReplayHeader(
                    DomFields.OptionalString(root, "game", string.Empty, string.Empty),
                    DomFields.RequiredString(root, "level", string.Empty),
                    ParseHex(DomFields.RequiredString(root, "levelHash", string.Empty), "levelHash"),
                    ParseSeed(DomFields.RequiredString(root, "seed", string.Empty)),
                    DomFields.RequiredInt(root, "ticksPerSecond", string.Empty, 1, 1000),
                    cheats,
                    root.TryGetValue("selectionBoxMaxSideUnits", out _)
                        ? DomFields.RequiredInt(root, "selectionBoxMaxSideUnits", string.Empty, 0, int.MaxValue)
                        : (int?)null,
                    LooksFromDom(root, trust),
                    SkirmishFromDom(root, trust),
                    spectating,
                    InlineLevelFromDom(root, trust));
            }
            catch (ArgumentException e)
            {
                throw new ContentFormatException(string.Empty, e.Message, e);
            }
        }

        /// <summary>Reads a replay from its DOM.</summary>
        /// <exception cref="ContentFormatException">Anything invalid; the path names the field.</exception>
        public static ReplayDocument FromDom(BJObject root, ContentTrust trust)
        {
            if (root == null)
            {
                throw new ArgumentNullException(nameof(root));
            }

            ContentDocument.ReadVersion(root, FormatName, CurrentVersion);
            DomFields.CheckKeys(root, string.Empty, trust, RootKeys);
            ReplayHeader header = ReadHeader(root, trust);

            BJArray namesDom = DomFields.RequiredArray(root, "commandNames", string.Empty);
            var names = new string[namesDom.Count];
            for (int i = 0; i < names.Length; i++)
            {
                names[i] = DomFields.AsString(namesDom[i], DomFields.Index("commandNames", i));
            }

            BJArray commandsDom = DomFields.RequiredArray(root, "commands", string.Empty);
            var commands = new ReplayCommand[commandsDom.Count];
            long tick = 0;
            for (int i = 0; i < commands.Length; i++)
            {
                string path = DomFields.Index("commands", i);
                BJObject dom = DomFields.AsObject(commandsDom[i], path);
                DomFields.CheckKeys(dom, path, trust, CommandKeys);
                long dt = DomFields.RequiredLong(dom, "dt", path);
                if (dt < 0)
                {
                    throw new ContentFormatException(DomFields.Path(path, "dt"), "commands must be in tick order");
                }

                tick += dt;
                int nameIndex = DomFields.RequiredInt(dom, "k", path, 0, names.Length - 1);
                int tribe = DomFields.RequiredInt(dom, "tribe", path, 0, 255);
                int source = DomFields.RequiredInt(dom, "src", path, 0, 255);
                long sequence = DomFields.RequiredLong(dom, "seq", path);
                if (sequence < 0 || sequence > uint.MaxValue)
                {
                    throw new ContentFormatException(DomFields.Path(path, "seq"), "out of range");
                }

                BJArray payload = DomFields.RequiredArray(dom, "p", path);
                if (payload.Count != 4)
                {
                    throw new ContentFormatException(DomFields.Path(path, "p"), "the payload has 4 fields");
                }

                string p = DomFields.Path(path, "p");
                byte[] blob = null;
                if (dom.TryGetValue("b", out BJValue blobValue))
                {
                    if (!blobValue.IsBinary)
                    {
                        throw new ContentFormatException(DomFields.Path(path, "b"), "the blob is binary data");
                    }

                    blob = blobValue.AsBinary().ToArray();
                }

                commands[i] = new ReplayCommand(tick, nameIndex, (byte)tribe, (byte)source, (uint)sequence,
                    DomFields.AsLong(payload[0], DomFields.Index(p, 0)), DomFields.AsLong(payload[1], DomFields.Index(p, 1)),
                    DomFields.AsLong(payload[2], DomFields.Index(p, 2)), DomFields.AsLong(payload[3], DomFields.Index(p, 3)), blob);
            }

            int every = DomFields.RequiredInt(root, "checkpointEvery", string.Empty, 1, int.MaxValue);
            BJArray checkpointsDom = DomFields.RequiredArray(root, "checkpoints", string.Empty);
            var checkpoints = new ReplayCheckpoint[checkpointsDom.Count];
            for (int i = 0; i < checkpoints.Length; i++)
            {
                string path = DomFields.Index("checkpoints", i);
                BJArray pair = DomFields.AsArray(checkpointsDom[i], path);
                if (pair.Count != 2)
                {
                    throw new ContentFormatException(path, "a checkpoint is [tick, hash]");
                }

                checkpoints[i] = new ReplayCheckpoint(DomFields.AsLong(pair[0], DomFields.Index(path, 0)),
                    ParseHex(DomFields.AsString(pair[1], DomFields.Index(path, 1)), DomFields.Index(path, 1)));
            }

            long endTick = DomFields.RequiredLong(root, "endTick", string.Empty);
            if (endTick < 0)
            {
                throw new ContentFormatException("endTick", "not negative");
            }

            uint finalHash = ParseHex(DomFields.RequiredString(root, "finalHash", string.Empty), "finalHash");
            return new ReplayDocument(header, names, commands, every, checkpoints, endTick, finalHash);
        }

        /// <summary>Indented JSON (debugging and tests).</summary>
        public static string ToJson(ReplayDocument replay) => ContentJson.Write(ToDom(replay));

        /// <summary>Reads a replay from JSON.</summary>
        /// <exception cref="ContentFormatException">Invalid.</exception>
        public static ReplayDocument FromJson(string json, ContentTrust trust) => FromDom(ContentJson.Read(json, trust), trust);

        /// <summary>The binary file (kind "RPLY").</summary>
        public static byte[] ToBinary(ReplayDocument replay) => ContentContainer.Encode(ToDom(replay), BinaryKind, CurrentVersion);

        /// <summary>Reads a replay file.</summary>
        /// <exception cref="ContentFormatException">Wrong kind, corrupted or invalid.</exception>
        public static ReplayDocument FromBinary(ReadOnlySpan<byte> file, ContentTrust trust) =>
            FromDom(ContentContainer.Decode(file, BinaryKind, trust), trust);

        /// <summary>"0a1b2c3d".</summary>
        public static string Hex(uint value) => value.ToString("x8", CultureInfo.InvariantCulture);

        private static uint ParseHex(string text, string path)
        {
            if (text.Length != 8 || !uint.TryParse(text, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint value))
            {
                throw new ContentFormatException(path, "expected 8 hexadecimal digits, got \"" + text + "\"");
            }

            return value;
        }

        private static ulong ParseSeed(string text)
        {
            if (!ulong.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out ulong seed))
            {
                throw new ContentFormatException("seed", "expected a decimal number, got \"" + text + "\"");
            }

            return seed;
        }

        private static Populous.Data.Levels.LevelDefinition InlineLevelFromDom(BJObject root, ContentTrust trust)
        {
            BJObject dom = DomFields.OptionalObject(root, "inlineLevel", string.Empty);
            return dom == null ? null : Populous.Data.Levels.LevelSerializer.FromDom(dom, trust);
        }

        private static Populous.Data.Skirmish.SkirmishSetup SkirmishFromDom(BJObject root, ContentTrust trust)
        {
            BJObject dom = DomFields.OptionalObject(root, "skirmish", string.Empty);
            return dom == null ? null : Populous.Data.Skirmish.SkirmishSerializer.FromDom(dom, trust);
        }

        private static MatchTribeLooks LooksFromDom(BJObject root, ContentTrust trust)
        {
            BJArray array = DomFields.OptionalArray(root, "looks", string.Empty);
            if (array == null)
            {
                return null;
            }

            if (array.Count != Populous.Core.Identity.TribeId.MaxTribes)
            {
                throw new ContentFormatException("looks", "one look per tribe (" + Populous.Core.Identity.TribeId.MaxTribes + "), got " + array.Count);
            }

            var looks = new TribeLook[array.Count];
            for (int i = 0; i < looks.Length; i++)
            {
                string path = DomFields.Index("looks", i);
                BJObject dom = DomFields.AsObject(array[i], path);
                DomFields.CheckKeys(dom, path, trust, LookKeys);
                looks[i] = new TribeLook(DomFields.RequiredString(dom, "colour", path),
                    DomFields.RequiredInt(dom, "shaman", path, 1, TribeLook.ShamanDesigns),
                    DomFields.RequiredInt(dom, "buildingStyle", path, 1, TribeLook.BuildingStyles));
            }

            return new MatchTribeLooks(looks);
        }
    }
}
