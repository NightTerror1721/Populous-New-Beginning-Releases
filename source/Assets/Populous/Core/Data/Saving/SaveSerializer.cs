using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using BinJson2;
using Populous.Core.Identity;
using Populous.Data.Content;
using Populous.Data.Levels;
using Populous.Data.Replays;
using Populous.Data.Skirmish;

namespace Populous.Data.Saving
{
    /// <summary>
    /// <see cref="SaveDocument"/> ⇄ the save file (kind "PSAV", plan F17.3 §3.3, D7): a BinJson2 container with one section
    /// each (header, setup, match, level, sim, replay, app), not compressed as a whole so <see cref="ReadHeader"/> decodes
    /// the header alone; the simulation state inside is Deflate. Sections of a newer build are kept and written back.
    /// Player data: everything is read as untrusted, within <see cref="Limits"/>.
    /// </summary>
    public static class SaveSerializer
    {
        /// <summary>Layout version written by this build (the container's content version).</summary>
        public const int FormatVersion = 1;

        /// <summary>Oldest file layout this build still reads (older ones need a converter, none yet).</summary>
        public const int MinFormatVersion = 1;

        /// <summary>Format name in the header section.</summary>
        public const string HeaderFormat = "populous-save";

        /// <summary>FourCC of the container.</summary>
        public static readonly BJFourCC Kind = new BJFourCC("PSAV");

        /// <summary>Largest simulation state read back (inflated).</summary>
        public const int MaxStateBytes = 512 << 20;

        /// <summary>Most app parts.</summary>
        public const int MaxAppParts = 64;

        private const string HeaderSection = "header";
        private const string SetupSection = "setup";
        private const string MatchSection = "match";
        private const string LevelSection = "level";
        private const string StateSection = "sim";
        private const string ReplaySection = "replay";
        private const string AppSection = "app";

        private static readonly string[] HeaderKeys =
        {
            ContentDocument.FormatKey, ContentDocument.VersionKey, "title", "note", "origin", "kind", "mode", "created", "saved",
            "overwrites", "playTicks", "ticksPerSecond", "levelId", "levelName", "world", "mapSize", "mapSource", "tribes", "rules",
            "game", "content", "build", "mods", "worldHash", "aiHash", "minimap", "screenshot", "samples",
        };

        // "mana" is no longer written (tribes have no mana pool, only spell charges); still accepted so older saves load.
        private static readonly string[] TribeKeys =
        {
            "tribe", "colour", "shaman", "human", "character", "skill", "team", "population", "buildings", "mana", "shamanLives", "alive",
        };

        private static readonly string[] RuleKeys = { "specialSpell", "startMana", "maxPopulation", "fog", "lineOfSight" };
        private static readonly string[] ModKeys = { "id", "version", "hash" };
        private static readonly string[] MatchKeys = { "localTribe", "spectating", "aiSeats" };
        private static readonly string[] SeatKeys = { "tribe", "character", "skill" };
        private static readonly string[] StateKeys = { "length", "deflate" };

        /// <summary>Read limits of a save (larger than other player files: the state of a big match).</summary>
        public static BJReadLimits Limits =>
            BJReadLimits.Pack.WithMaxDecodedBytes(256L << 20).WithMaxDepth(32).WithMaxBinaryBytes(128 << 20).WithMaxSections(64);

        /// <summary>The file of <paramref name="save"/>.</summary>
        public static byte[] ToBinary(SaveDocument save)
        {
            if (save == null)
            {
                throw new ArgumentNullException(nameof(save));
            }

            using (var sections = new BJSectionsWriter())
            {
                sections.Add(HeaderSection, 1, HeaderToDom(save.Header ?? throw new ArgumentException("no header", nameof(save))));
                if (save.Setup != null)
                {
                    sections.Add(SetupSection, 1, ReplaySerializer.HeaderToDom(save.Setup));
                }

                sections.Add(MatchSection, 1, MatchToDom(save.Match ?? new SaveMatchData()));
                if (save.Level != null)
                {
                    sections.Add(LevelSection, (uint)LevelSerializer.CurrentVersion, LevelSerializer.ToDom(save.Level, ContentEncoding.Binary));
                }

                if (save.State != null)
                {
                    var state = new BJObject();
                    state.Add("length", save.State.Length);
                    state.Add("deflate", BJValue.FromBinary(Deflate(save.State)));
                    sections.Add(StateSection, 1, state);
                }

                if (save.Replay != null)
                {
                    sections.Add(ReplaySection, (uint)ReplaySerializer.CurrentVersion, ReplaySerializer.ToDom(save.Replay));
                }

                var app = new BJObject();
                foreach (KeyValuePair<string, byte[]> part in Sorted(save.AppParts))
                {
                    app.Add(part.Key, BJValue.FromBinary(part.Value ?? Array.Empty<byte>()));
                }

                sections.Add(AppSection, 1, app);
                for (int i = 0; i < save.Unknown.Count; i++)
                {
                    sections.AddRaw(save.Unknown[i].Name, save.Unknown[i].Version, save.Unknown[i].Bytes);
                }

                return BJContainer.Encode(sections, new BJEncodeOptions(Kind, FormatVersion, BJCompression.None));
            }
        }

        /// <summary>Reads only the header of a save file (the Load panel), and the file's layout version.</summary>
        /// <exception cref="ContentFormatException">Not a save, broken, or its header is invalid.</exception>
        public static SaveHeader ReadHeader(ReadOnlySpan<byte> file, out int formatVersion)
        {
            using (BJDocument document = Open(file))
            {
                formatVersion = (int)document.ContentVersion;
                return Read(() => HeaderFromDom(Section(document, HeaderSection)), HeaderSection);
            }
        }

        /// <summary>Reads a whole save file.</summary>
        /// <exception cref="ContentFormatException">Not a save, broken, a newer layout, or any section invalid.</exception>
        public static SaveDocument FromBinary(ReadOnlySpan<byte> file)
        {
            using (BJDocument document = Open(file))
            {
                if (document.ContentVersion > FormatVersion)
                {
                    throw new ContentFormatException(string.Empty, "save layout " + document.ContentVersion + " is newer than this build's " + FormatVersion);
                }

                if (document.ContentVersion < MinFormatVersion)
                {
                    throw new ContentFormatException(string.Empty, "save layout " + document.ContentVersion + " is no longer read");
                }

                var save = new SaveDocument { Header = Read(() => HeaderFromDom(Section(document, HeaderSection)), HeaderSection) };
                if (document.HasSection(SetupSection))
                {
                    save.Setup = Read(() => ReplaySerializer.HeaderFromDom(Section(document, SetupSection), ContentTrust.Untrusted), SetupSection);
                }

                save.Match = Read(() => MatchFromDom(Section(document, MatchSection)), MatchSection);
                if (document.HasSection(LevelSection))
                {
                    save.Level = Read(() => LevelSerializer.FromDom(Section(document, LevelSection), ContentTrust.Untrusted), LevelSection);
                }

                if (document.HasSection(StateSection))
                {
                    save.State = Read(() => StateFromDom(Section(document, StateSection)), StateSection);
                }

                if (document.HasSection(ReplaySection))
                {
                    save.Replay = Read(() => ReplaySerializer.FromDom(Section(document, ReplaySection), ContentTrust.Untrusted), ReplaySection);
                }

                if (document.HasSection(AppSection))
                {
                    Read(() => AppFromDom(Section(document, AppSection), save.AppParts), AppSection);
                }

                for (int i = 0; i < document.SectionCount; i++)
                {
                    BJSectionInfo info = document.GetSection(i);
                    if (!IsKnown(info.Name))
                    {
                        save.Unknown.Add(new SaveSection(info.Name, info.Version, document.GetRawSection(info.Name).ToArray()));
                    }
                }

                return save;
            }
        }

        // ------------------------------------------------------------------ header

        /// <summary>The DOM of a header.</summary>
        public static BJObject HeaderToDom(SaveHeader header)
        {
            if (header == null)
            {
                throw new ArgumentNullException(nameof(header));
            }

            BJObject root = ContentDocument.NewRoot(HeaderFormat, FormatVersion);
            root.Add("title", header.Title ?? string.Empty);
            root.Add("note", header.Note ?? string.Empty);
            root.Add("origin", (int)header.Origin);
            root.Add("kind", (int)header.Kind);
            root.Add("mode", (int)header.Mode);
            root.Add("created", header.CreatedUtcTicks);
            root.Add("saved", header.SavedUtcTicks);
            root.Add("overwrites", header.Overwrites);
            root.Add("playTicks", header.PlayTicks);
            root.Add("ticksPerSecond", header.TicksPerSecond);
            root.Add("levelId", header.LevelId ?? string.Empty);
            root.Add("levelName", header.LevelName ?? string.Empty);
            root.Add("world", header.WorldId ?? string.Empty);
            root.Add("mapSize", header.MapSize);
            root.Add("mapSource", header.MapSource ?? string.Empty);
            var tribes = new BJArray(header.Tribes.Count);
            foreach (SaveTribeSummary tribe in header.Tribes)
            {
                var dom = new BJObject();
                dom.Add("tribe", tribe.Tribe);
                if (tribe.Colour != null)
                {
                    dom.Add("colour", tribe.Colour);
                }

                if (tribe.Shaman != null)
                {
                    dom.Add("shaman", tribe.Shaman);
                }

                dom.Add("human", tribe.Human);
                if (tribe.Character != null)
                {
                    dom.Add("character", tribe.Character);
                }

                if (tribe.Skill != null)
                {
                    dom.Add("skill", tribe.Skill);
                }

                dom.Add("team", tribe.Team);
                dom.Add("population", tribe.Population);
                dom.Add("buildings", tribe.Buildings);
                dom.Add("shamanLives", tribe.ShamanLives);
                dom.Add("alive", tribe.Alive);
                tribes.Add(dom);
            }

            root.Add("tribes", tribes);
            SaveRules rules = header.Rules ?? new SaveRules();
            var rulesDom = new BJObject();
            if (rules.SpecialSpell != null)
            {
                rulesDom.Add("specialSpell", rules.SpecialSpell);
            }

            rulesDom.Add("startMana", rules.StartMana);
            rulesDom.Add("maxPopulation", rules.MaxPopulation);
            rulesDom.Add("fog", rules.Fog);
            rulesDom.Add("lineOfSight", rules.LineOfSight);
            root.Add("rules", rulesDom);
            root.Add("game", header.GameVersion ?? string.Empty);
            root.Add("content", header.ContentFingerprint ?? string.Empty);
            root.Add("build", header.Build ?? string.Empty);
            var mods = new BJArray(header.Mods.Count);
            foreach (SaveModInfo mod in header.Mods)
            {
                var dom = new BJObject();
                dom.Add("id", mod.Id);
                dom.Add("version", mod.Version);
                dom.Add("hash", mod.Hash);
                mods.Add(dom);
            }

            root.Add("mods", mods);
            root.Add("worldHash", Hex(header.WorldHash));
            root.Add("aiHash", Hex(header.AiHash));
            if (header.Minimap != null)
            {
                root.Add("minimap", BJValue.FromBinary(header.Minimap));
            }

            if (header.Screenshot != null)
            {
                root.Add("screenshot", BJValue.FromBinary(header.Screenshot));
            }

            var samples = new BJArray(header.PopulationSamples.Count);
            foreach (int[] series in header.PopulationSamples)
            {
                var dom = new BJArray(series?.Length ?? 0);
                for (int i = 0; series != null && i < series.Length; i++)
                {
                    dom.Add(series[i]);
                }

                samples.Add(dom);
            }

            root.Add("samples", samples);
            return root;
        }

        /// <summary>Reads a header from its DOM (player data: untrusted).</summary>
        /// <exception cref="ContentFormatException">Anything invalid; the path names the field.</exception>
        public static SaveHeader HeaderFromDom(BJObject root)
        {
            if (root == null)
            {
                throw new ArgumentNullException(nameof(root));
            }

            ContentDocument.ReadVersion(root, HeaderFormat, FormatVersion);
            DomFields.CheckKeys(root, string.Empty, ContentTrust.Untrusted, HeaderKeys);
            var header = new SaveHeader
            {
                Title = DomFields.OptionalString(root, "title", string.Empty, string.Empty),
                Note = DomFields.OptionalString(root, "note", string.Empty, string.Empty),
                Origin = (SaveOrigin)DomFields.RequiredInt(root, "origin", string.Empty, (int)SaveOrigin.Manual, (int)SaveOrigin.Auto),
                Kind = (SaveKind)DomFields.RequiredInt(root, "kind", string.Empty, (int)SaveKind.Level, (int)SaveKind.CampaignMap),
                Mode = (SaveMode)DomFields.RequiredInt(root, "mode", string.Empty, (int)SaveMode.Skirmish, (int)SaveMode.Level),
                CreatedUtcTicks = NonNegative(DomFields.RequiredLong(root, "created", string.Empty), "created"),
                SavedUtcTicks = NonNegative(DomFields.RequiredLong(root, "saved", string.Empty), "saved"),
                Overwrites = DomFields.OptionalInt(root, "overwrites", string.Empty, 0, 0, int.MaxValue),
                PlayTicks = NonNegative(DomFields.RequiredLong(root, "playTicks", string.Empty), "playTicks"),
                TicksPerSecond = DomFields.RequiredInt(root, "ticksPerSecond", string.Empty, 1, 1000),
                LevelId = DomFields.OptionalString(root, "levelId", string.Empty, string.Empty),
                LevelName = DomFields.OptionalString(root, "levelName", string.Empty, string.Empty),
                WorldId = DomFields.OptionalString(root, "world", string.Empty, string.Empty),
                MapSize = DomFields.OptionalInt(root, "mapSize", string.Empty, 0, 0, 4096),
                MapSource = DomFields.OptionalString(root, "mapSource", string.Empty, string.Empty),
                GameVersion = DomFields.OptionalString(root, "game", string.Empty, string.Empty),
                ContentFingerprint = DomFields.OptionalString(root, "content", string.Empty, string.Empty),
                Build = DomFields.OptionalString(root, "build", string.Empty, string.Empty),
                WorldHash = ParseHex(DomFields.RequiredString(root, "worldHash", string.Empty), "worldHash"),
                AiHash = ParseHex(DomFields.RequiredString(root, "aiHash", string.Empty), "aiHash"),
                Minimap = Image(root, "minimap"),
                Screenshot = Image(root, "screenshot"),
            };

            BJArray tribes = DomFields.OptionalArray(root, "tribes", string.Empty);
            for (int i = 0; tribes != null && i < tribes.Count; i++)
            {
                if (i >= TribeId.MaxTribes)
                {
                    throw new ContentFormatException("tribes", "more than " + TribeId.MaxTribes + " tribes");
                }

                string path = DomFields.Index("tribes", i);
                BJObject dom = DomFields.AsObject(tribes[i], path);
                DomFields.CheckKeys(dom, path, ContentTrust.Untrusted, TribeKeys);
                header.Tribes.Add(new SaveTribeSummary
                {
                    Tribe = DomFields.RequiredInt(dom, "tribe", path, 1, TribeId.MaxTribes),
                    Colour = DomFields.OptionalString(dom, "colour", path, null),
                    Shaman = DomFields.OptionalString(dom, "shaman", path, null),
                    Human = DomFields.OptionalBool(dom, "human", path, false),
                    Character = DomFields.OptionalString(dom, "character", path, null),
                    Skill = DomFields.OptionalString(dom, "skill", path, null),
                    Team = DomFields.OptionalInt(dom, "team", path, 0, 0, TribeId.MaxTribes),
                    Population = DomFields.OptionalInt(dom, "population", path, 0, 0, int.MaxValue),
                    Buildings = DomFields.OptionalInt(dom, "buildings", path, 0, 0, int.MaxValue),
                    ShamanLives = DomFields.OptionalInt(dom, "shamanLives", path, -1, -1, int.MaxValue),
                    Alive = DomFields.OptionalBool(dom, "alive", path, true),
                });
            }

            BJObject rules = DomFields.OptionalObject(root, "rules", string.Empty);
            if (rules != null)
            {
                DomFields.CheckKeys(rules, "rules", ContentTrust.Untrusted, RuleKeys);
                header.Rules = new SaveRules
                {
                    SpecialSpell = DomFields.OptionalString(rules, "specialSpell", "rules", null),
                    StartMana = DomFields.OptionalInt(rules, "startMana", "rules", 0, 0, int.MaxValue),
                    MaxPopulation = DomFields.OptionalInt(rules, "maxPopulation", "rules", 0, 0, int.MaxValue),
                    Fog = DomFields.OptionalBool(rules, "fog", "rules", false),
                    LineOfSight = DomFields.OptionalBool(rules, "lineOfSight", "rules", false),
                };
            }

            BJArray mods = DomFields.OptionalArray(root, "mods", string.Empty);
            for (int i = 0; mods != null && i < mods.Count; i++)
            {
                string path = DomFields.Index("mods", i);
                BJObject dom = DomFields.AsObject(mods[i], path);
                DomFields.CheckKeys(dom, path, ContentTrust.Untrusted, ModKeys);
                header.Mods.Add(new SaveModInfo(DomFields.RequiredString(dom, "id", path), DomFields.OptionalString(dom, "version", path, string.Empty),
                    DomFields.OptionalString(dom, "hash", path, string.Empty)));
            }

            BJArray samples = DomFields.OptionalArray(root, "samples", string.Empty);
            for (int i = 0; samples != null && i < samples.Count; i++)
            {
                if (i >= TribeId.MaxTribes)
                {
                    throw new ContentFormatException("samples", "more than " + TribeId.MaxTribes + " series");
                }

                string path = DomFields.Index("samples", i);
                BJArray series = DomFields.AsArray(samples[i], path);
                if (series.Count > SaveHeader.MaxSamples)
                {
                    throw new ContentFormatException(path, "more than " + SaveHeader.MaxSamples + " samples");
                }

                var values = new int[series.Count];
                for (int j = 0; j < values.Length; j++)
                {
                    values[j] = DomFields.InRange(DomFields.AsInt(series[j], DomFields.Index(path, j)), 0, int.MaxValue, DomFields.Index(path, j));
                }

                header.PopulationSamples.Add(values);
            }

            return header;
        }

        // ------------------------------------------------------------------ match, state, app

        private static BJObject MatchToDom(SaveMatchData match)
        {
            var root = new BJObject();
            root.Add("localTribe", match.LocalTribe);
            root.Add("spectating", match.Spectating);
            if (match.AiSeats != null)
            {
                var seats = new BJArray(match.AiSeats.Count);
                foreach (AiSeat seat in match.AiSeats)
                {
                    var dom = new BJObject();
                    dom.Add("tribe", (int)seat.Tribe.Raw);
                    if (seat.Character != null)
                    {
                        dom.Add("character", seat.Character);
                    }

                    if (seat.Skill != null)
                    {
                        dom.Add("skill", seat.Skill);
                    }

                    seats.Add(dom);
                }

                root.Add("aiSeats", seats);
            }

            return root;
        }

        private static SaveMatchData MatchFromDom(BJObject root)
        {
            DomFields.CheckKeys(root, MatchSection, ContentTrust.Untrusted, MatchKeys);
            var match = new SaveMatchData
            {
                LocalTribe = DomFields.OptionalInt(root, "localTribe", MatchSection, 0, 0, TribeId.MaxTribes),
                Spectating = DomFields.OptionalBool(root, "spectating", MatchSection, false),
            };
            BJArray seats = DomFields.OptionalArray(root, "aiSeats", MatchSection);
            if (seats != null)
            {
                if (seats.Count > TribeId.MaxTribes)
                {
                    throw new ContentFormatException(MatchSection + ".aiSeats", "more than " + TribeId.MaxTribes + " seats");
                }

                match.AiSeats = new List<AiSeat>(seats.Count);
                for (int i = 0; i < seats.Count; i++)
                {
                    string path = DomFields.Index(MatchSection + ".aiSeats", i);
                    BJObject dom = DomFields.AsObject(seats[i], path);
                    DomFields.CheckKeys(dom, path, ContentTrust.Untrusted, SeatKeys);
                    match.AiSeats.Add(new AiSeat(TribeId.FromRaw(DomFields.RequiredInt(dom, "tribe", path, 1, TribeId.MaxTribes)),
                        DomFields.OptionalString(dom, "character", path, null), DomFields.OptionalString(dom, "skill", path, null)));
                }
            }

            return match;
        }

        private static byte[] StateFromDom(BJObject root)
        {
            DomFields.CheckKeys(root, StateSection, ContentTrust.Untrusted, StateKeys);
            int length = DomFields.RequiredInt(root, "length", StateSection, 0, MaxStateBytes);
            BJValue packed = DomFields.Required(root, "deflate", StateSection);
            if (!packed.IsBinary)
            {
                throw new ContentFormatException(StateSection + ".deflate", "not binary data");
            }

            // Deflate expands at most ~1032:1: a larger claimed length is a broken (or hostile) file, refused before allocating it.
            ReadOnlySpan<byte> bytes = packed.AsBinary().Span;
            if (length > (bytes.Length * 1032L) + 1024)
            {
                throw new ContentFormatException(StateSection + ".length", length + " bytes cannot come from " + bytes.Length + " deflated bytes");
            }

            return Inflate(bytes, length);
        }

        private static void AppFromDom(BJObject root, Dictionary<string, byte[]> into)
        {
            if (root.Count > MaxAppParts)
            {
                throw new ContentFormatException(AppSection, "more than " + MaxAppParts + " parts");
            }

            foreach (KeyValuePair<string, BJValue> part in root)
            {
                if (!part.Value.IsBinary)
                {
                    throw new ContentFormatException(DomFields.Path(AppSection, part.Key), "not binary data");
                }

                into[part.Key] = part.Value.AsBinary().ToArray();
            }
        }

        // ------------------------------------------------------------------ helpers

        private static BJDocument Open(ReadOnlySpan<byte> file)
        {
            try
            {
                // Sections are checked when read, not all up front: the header of a save whose state is broken still lists.
                BJDocument document = BJContainer.Decode(file, Limits, null, Kind, validateValues: false);
                if (!document.HasSections)
                {
                    document.Dispose();
                    throw new ContentFormatException(string.Empty, "a save has sections");
                }

                return document;
            }
            catch (BJFormatException e)
            {
                throw new ContentFormatException(string.Empty, "invalid save file: " + e.Message, e);
            }
        }

        private static BJObject Section(BJDocument document, string name)
        {
            if (!document.HasSection(name))
            {
                throw new ContentFormatException(name, "missing section");
            }

            try
            {
                BJValue value = document.ReadSection(name);
                return DomFields.AsObject(value, name);
            }
            catch (BJFormatException e)
            {
                throw new ContentFormatException(name, e.Message, e);
            }
        }

        private static T Read<T>(Func<T> read, string section)
        {
            try
            {
                return read();
            }
            catch (ContentFormatException e)
            {
                throw new ContentFormatException(section, e.Message, e);
            }
            catch (BJFormatException e)
            {
                throw new ContentFormatException(section, "invalid section: " + e.Message, e);
            }
        }

        private static void Read(Action read, string section) => Read(() =>
        {
            read();
            return 0;
        }, section);

        private static bool IsKnown(string name) =>
            name == HeaderSection || name == SetupSection || name == MatchSection || name == LevelSection || name == StateSection
            || name == ReplaySection || name == AppSection;

        private static IEnumerable<KeyValuePair<string, byte[]>> Sorted(Dictionary<string, byte[]> parts)
        {
            var keys = new List<string>(parts.Keys);
            keys.Sort(StringComparer.Ordinal);
            foreach (string key in keys)
            {
                yield return new KeyValuePair<string, byte[]>(key, parts[key]);
            }
        }

        private static byte[] Image(BJObject root, string key)
        {
            if (!root.TryGetValue(key, out BJValue value))
            {
                return null;
            }

            if (!value.IsBinary || value.AsBinary().Length > SaveHeader.MaxImageBytes)
            {
                throw new ContentFormatException(key, "not an image of at most " + SaveHeader.MaxImageBytes + " bytes");
            }

            return value.AsBinary().ToArray();
        }

        private static long NonNegative(long value, string path) =>
            value >= 0 ? value : throw new ContentFormatException(path, "negative");

        private static byte[] Deflate(byte[] raw)
        {
            using (var packed = new MemoryStream(raw.Length / 8 + 64))
            {
                using (var deflate = new DeflateStream(packed, CompressionLevel.Fastest, true))
                {
                    deflate.Write(raw, 0, raw.Length);
                }

                return packed.ToArray();
            }
        }

        private static byte[] Inflate(ReadOnlySpan<byte> packed, int length)
        {
            var raw = new byte[length];
            using (var input = new MemoryStream(packed.ToArray(), false))
            using (var inflate = new DeflateStream(input, CompressionMode.Decompress))
            {
                int read = 0;
                while (read < length)
                {
                    int n = inflate.Read(raw, read, length - read);
                    if (n <= 0)
                    {
                        throw new ContentFormatException(StateSection, "the state ends after " + read + " of " + length + " bytes");
                    }

                    read += n;
                }

                if (inflate.ReadByte() >= 0)
                {
                    throw new ContentFormatException(StateSection, "the state is longer than " + length + " bytes");
                }
            }

            return raw;
        }

        private static string Hex(uint value) => value.ToString("x8", CultureInfo.InvariantCulture);

        private static uint ParseHex(string text, string path) =>
            text.Length == 8 && uint.TryParse(text, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint value)
                ? value
                : throw new ContentFormatException(path, "expected 8 hex digits");
    }
}
