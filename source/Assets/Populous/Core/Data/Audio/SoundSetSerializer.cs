using System;
using System.Collections.Generic;
using BinJson2;
using Populous.Data.Content;

namespace Populous.Data.Audio
{
    /// <summary>
    /// <see cref="SoundSet"/> ⇄ BinJson2 DOM ⇄ JSON (<c>Content/Audio/sounds.json</c>) or the baked <c>.bjson</c>. Format
    /// <c>populous.audio.sounds</c> (kind "PSND"), version 1 (plan F14.2). Fields at their default are not written.
    /// </summary>
    public static class SoundSetSerializer
    {
        /// <summary>Version written by this build.</summary>
        public const int FormatVersion = 1;

        /// <summary>Format name.</summary>
        public const string Format = "populous.audio.sounds";

        /// <summary>FourCC of the baked file.</summary>
        public static readonly BJFourCC Kind = new BJFourCC("PSND");

        private static readonly string[] RootKeys = { ContentDocument.FormatKey, ContentDocument.VersionKey, "sounds", "clipLoops" };

        private static readonly string[] SoundKeys =
        {
            "id", "original", "clips", "other", "volume", "priority", "pitchJitter", "bus", "space", "loop", "exclusive",
            "cooldownMs", "ownerFilter", "ownShamanAlwaysAudible", "range",
        };

        private static readonly string[] LoopKeys = { "clip", "start", "end" };

        private static readonly string[] BusNames = { "effects", "voices", "ui", "ambience" };

        private static readonly string[] SpaceNames = { "positional", "fixed" };

        /// <summary>The DOM of <paramref name="value"/>.</summary>
        public static BJObject ToDom(SoundSet value)
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            BJObject root = ContentDocument.NewRoot(Format, FormatVersion);
            var sounds = new BJArray(value.Sounds.Count);
            for (int i = 0; i < value.Sounds.Count; i++)
            {
                sounds.Add(SoundToDom(value.Sounds[i]));
            }

            root.Add("sounds", sounds);
            if (value.Loops.Count > 0)
            {
                var loops = new BJArray(value.Loops.Count);
                for (int i = 0; i < value.Loops.Count; i++)
                {
                    var loop = new BJObject();
                    loop.Add("clip", value.Loops[i].Clip);
                    loop.Add("start", value.Loops[i].Start);
                    loop.Add("end", value.Loops[i].End);
                    loops.Add(loop);
                }

                root.Add("clipLoops", loops);
            }

            return root;
        }

        /// <summary>Reads a set.</summary>
        /// <exception cref="ContentFormatException">A field is missing or out of range, or an id repeats.</exception>
        public static SoundSet FromDom(BJObject root, ContentTrust trust)
        {
            if (root == null)
            {
                throw new ArgumentNullException(nameof(root));
            }

            ContentDocument.ReadVersion(root, Format, FormatVersion);
            DomFields.CheckKeys(root, string.Empty, trust, RootKeys);
            BJArray array = DomFields.RequiredArray(root, "sounds", string.Empty);
            var sounds = new List<SoundDefinition>(array.Count);
            var ids = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < array.Count; i++)
            {
                string path = DomFields.Index("sounds", i);
                SoundDefinition sound = SoundFromDom(DomFields.AsObject(array[i], path), path, trust);
                if (!ids.Add(sound.Id))
                {
                    throw new ContentFormatException(DomFields.Path(path, "id"), "\"" + sound.Id + "\" twice");
                }

                sounds.Add(sound);
            }

            var loops = new List<ClipLoop>();
            BJArray loopArray = DomFields.OptionalArray(root, "clipLoops", string.Empty);
            for (int i = 0; loopArray != null && i < loopArray.Count; i++)
            {
                string path = DomFields.Index("clipLoops", i);
                BJObject dom = DomFields.AsObject(loopArray[i], path);
                DomFields.CheckKeys(dom, path, trust, LoopKeys);
                string clip = ClipKey(DomFields.RequiredString(dom, "clip", path), DomFields.Path(path, "clip"));
                int start = DomFields.RequiredInt(dom, "start", path, 0, int.MaxValue - 1);
                int end = DomFields.RequiredInt(dom, "end", path, start + 1, int.MaxValue);
                loops.Add(new ClipLoop(clip, start, end));
            }

            return new SoundSet(sounds, loops);
        }

        /// <summary>Indented JSON.</summary>
        public static string ToJson(SoundSet value) => ContentJson.Write(ToDom(value));

        /// <summary>Reads JSON.</summary>
        public static SoundSet FromJson(string json, ContentTrust trust) => FromDom(ContentJson.Read(json, trust), trust);

        /// <summary>The baked file.</summary>
        public static byte[] ToBinary(SoundSet value) => ContentContainer.Encode(ToDom(value), Kind, FormatVersion);

        /// <summary>Reads the baked file.</summary>
        public static SoundSet FromBinary(ReadOnlySpan<byte> file, ContentTrust trust) => FromDom(ContentContainer.Decode(file, Kind, trust), trust);

        private static BJObject SoundToDom(SoundDefinition s)
        {
            var dom = new BJObject();
            dom.Add("id", s.Id);
            if (s.Original >= 0)
            {
                dom.Add("original", s.Original);
            }

            dom.Add("clips", Strings(s.Clips));
            if (s.OtherClips.Length > 0)
            {
                dom.Add("other", Strings(s.OtherClips));
            }

            dom.Add("volume", s.Volume);
            dom.Add("priority", s.Priority);
            if (s.PitchJitter != 0)
            {
                dom.Add("pitchJitter", s.PitchJitter);
            }

            dom.Add("bus", BusNames[(int)s.Bus]);
            if (s.Space != SoundSpace.Positional)
            {
                dom.Add("space", SpaceNames[(int)s.Space]);
            }

            if (s.Loop)
            {
                dom.Add("loop", true);
            }

            if (!string.IsNullOrEmpty(s.ExclusiveGroup))
            {
                dom.Add("exclusive", s.ExclusiveGroup);
            }

            if (s.CooldownMs != 0)
            {
                dom.Add("cooldownMs", s.CooldownMs);
            }

            if (s.OwnerFilter >= 0)
            {
                dom.Add("ownerFilter", s.OwnerFilter);
            }

            if (s.OwnShamanAlwaysAudible)
            {
                dom.Add("ownShamanAlwaysAudible", true);
            }

            if (s.Range != 0)
            {
                dom.Add("range", s.Range);
            }

            return dom;
        }

        private static SoundDefinition SoundFromDom(BJObject dom, string path, ContentTrust trust)
        {
            DomFields.CheckKeys(dom, path, trust, SoundKeys);
            string id = DomFields.RequiredString(dom, "id", path);
            if (id.Length == 0 || id.Length > 128)
            {
                throw new ContentFormatException(DomFields.Path(path, "id"), "expected 1 … 128 characters");
            }

            return new SoundDefinition
            {
                Id = id,
                Original = DomFields.OptionalInt(dom, "original", path, -1, -1, 0xffff),
                Clips = ClipList(dom, "clips", path, true),
                OtherClips = ClipList(dom, "other", path, false),
                Volume = DomFields.OptionalInt(dom, "volume", path, SoundDefinition.DefaultVolume, 0, SoundDefinition.MaxVolume),
                Priority = DomFields.OptionalInt(dom, "priority", path, SoundDefinition.DefaultPriority, 0, 255),
                PitchJitter = DomFields.OptionalInt(dom, "pitchJitter", path, 0, 0, SoundDefinition.MaxPitchJitter),
                Bus = (SoundBus)Named(dom, "bus", path, BusNames, 0),
                Space = (SoundSpace)Named(dom, "space", path, SpaceNames, 0),
                Loop = DomFields.OptionalBool(dom, "loop", path, false),
                ExclusiveGroup = DomFields.OptionalString(dom, "exclusive", path, null),
                CooldownMs = DomFields.OptionalInt(dom, "cooldownMs", path, 0, 0, 60_000),
                OwnerFilter = DomFields.OptionalInt(dom, "ownerFilter", path, -1, -1, 255),
                OwnShamanAlwaysAudible = DomFields.OptionalBool(dom, "ownShamanAlwaysAudible", path, false),
                Range = DomFields.OptionalInt(dom, "range", path, 0, 0, 1 << 24),
            };
        }

        private static string[] ClipList(BJObject dom, string key, string path, bool required)
        {
            BJArray array = required ? DomFields.RequiredArray(dom, key, path) : DomFields.OptionalArray(dom, key, path);
            if (array == null || array.Count == 0)
            {
                return Array.Empty<string>();
            }

            var clips = new string[array.Count];
            for (int i = 0; i < clips.Length; i++)
            {
                string at = DomFields.Index(DomFields.Path(path, key), i);
                clips[i] = ClipKey(DomFields.AsString(array[i], at), at);
            }

            return clips;
        }

        // A clip key is a relative path without extension: segments of letters, digits, '_', '-' and '.', no empty
        // segment, no "..". Nothing that could root it (':', '\\', a leading '/') once a mod joins it to its folder.
        private static string ClipKey(string key, string path)
        {
            bool bad = string.IsNullOrEmpty(key) || key.Length > 200 || key[0] == '/' || key[key.Length - 1] == '/'
                || key.Contains("//") || key.Contains("..");
            for (int i = 0; !bad && i < key.Length; i++)
            {
                char c = key[i];
                bad = !((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_' || c == '-' || c == '.' || c == '/');
            }

            if (bad)
            {
                throw new ContentFormatException(path, "bad clip key \"" + key + "\"");
            }

            return key;
        }

        private static int Named(BJObject dom, string key, string path, string[] names, int fallback)
        {
            string name = DomFields.OptionalString(dom, key, path, null);
            if (name == null)
            {
                return fallback;
            }

            int found = Array.IndexOf(names, name);
            if (found < 0)
            {
                throw new ContentFormatException(DomFields.Path(path, key), "expected one of " + string.Join(", ", names));
            }

            return found;
        }

        private static BJArray Strings(string[] values)
        {
            var array = new BJArray(values.Length);
            for (int i = 0; i < values.Length; i++)
            {
                array.Add(values[i]);
            }

            return array;
        }
    }
}
