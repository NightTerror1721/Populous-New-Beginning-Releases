using System;
using BinJson2;
using Populous.Data.Content;

namespace Populous.Data.Audio
{
    /// <summary>
    /// <see cref="AudioRules"/> ⇄ BinJson2 DOM ⇄ JSON (<c>Content/Audio/audio.json</c>) or the baked <c>.bjson</c>. Format
    /// <c>populous.audio.rules</c> (kind "PAUR"), version 1 (plan F14.2). Missing fields keep the original's values.
    /// </summary>
    public static class AudioRulesSerializer
    {
        /// <summary>Version written by this build.</summary>
        public const int FormatVersion = 1;

        /// <summary>Format name.</summary>
        public const string Format = "populous.audio.rules";

        /// <summary>FourCC of the baked file.</summary>
        public static readonly BJFourCC Kind = new BJFourCC("PAUR");

        private static readonly string[] RootKeys = { ContentDocument.FormatKey, ContentDocument.VersionKey, "voices", "listener", "stopFadeMs", "loopHoldMs", "ui", "ambience", "music" };

        private static readonly string[] VoiceKeys = { "max", "classic", "startsPerFrame" };

        private static readonly string[] ListenerKeys = { "ahead", "range" };

        private static readonly string[] AmbienceKeys =
        {
            "updateHz", "area", "highLand", "smoothMs", "topLoops", "frameHz", "oneIn", "shield", "war", "defaultProfile", "profiles", "worlds",
        };

        private static readonly string[] AreaKeys = { "behind", "halfWidth" };

        private static readonly string[] OneInKeys = { "birds", "seagulls", "space" };

        private static readonly string[] WarKeys = { "sound", "from", "share" };

        private static readonly string[] ShieldKeys = { "sound", "status" };

        private static readonly string[] ProfileKeys = { "id", "land", "coast", "highLand", "sea", "space", "birds", "seagulls", "spaceSpot" };

        /// <summary>The DOM of <paramref name="value"/>.</summary>
        public static BJObject ToDom(AudioRules value)
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            BJObject root = ContentDocument.NewRoot(Format, FormatVersion);
            var voices = new BJObject();
            voices.Add("max", value.MaxVoices);
            voices.Add("classic", value.ClassicMaxVoices);
            voices.Add("startsPerFrame", value.MaxStartsPerFrame);
            root.Add("voices", voices);
            var listener = new BJObject();
            listener.Add("ahead", value.ListenerAhead);
            listener.Add("range", value.Range);
            root.Add("listener", listener);
            root.Add("stopFadeMs", value.StopFadeMs);
            root.Add("loopHoldMs", value.LoopHoldMs);
            var ui = new BJObject();
            for (int i = 0; i < UiSounds.Count; i++)
            {
                string sound = i < value.Ui.Length ? value.Ui[i] : null;
                ui.Add(UiSounds.Key((UiSound)i), sound ?? string.Empty); // "" = silent
            }

            root.Add("ui", ui);
            root.Add("ambience", AmbienceToDom(value.Ambience ?? new AmbienceRules()));
            root.Add("music", MusicRulesDom.ToDom(value.Music ?? new MusicRules()));
            return root;
        }

        /// <summary>Reads the rules.</summary>
        /// <exception cref="ContentFormatException">A field is out of range.</exception>
        public static AudioRules FromDom(BJObject root, ContentTrust trust)
        {
            if (root == null)
            {
                throw new ArgumentNullException(nameof(root));
            }

            ContentDocument.ReadVersion(root, Format, FormatVersion);
            DomFields.CheckKeys(root, string.Empty, trust, RootKeys);
            var rules = new AudioRules();
            BJObject voices = DomFields.OptionalObject(root, "voices", string.Empty);
            if (voices != null)
            {
                DomFields.CheckKeys(voices, "voices", trust, VoiceKeys);
                rules.MaxVoices = DomFields.OptionalInt(voices, "max", "voices", rules.MaxVoices, 1, 256);
                rules.ClassicMaxVoices = DomFields.OptionalInt(voices, "classic", "voices", rules.ClassicMaxVoices, 1, 256);
                rules.MaxStartsPerFrame = DomFields.OptionalInt(voices, "startsPerFrame", "voices", rules.MaxStartsPerFrame, 1, 256);
            }

            BJObject listener = DomFields.OptionalObject(root, "listener", string.Empty);
            if (listener != null)
            {
                DomFields.CheckKeys(listener, "listener", trust, ListenerKeys);
                rules.ListenerAhead = DomFields.OptionalInt(listener, "ahead", "listener", rules.ListenerAhead, 0, 1 << 20);
                rules.Range = DomFields.OptionalInt(listener, "range", "listener", rules.Range, 1, 1 << 24);
            }

            rules.StopFadeMs = DomFields.OptionalInt(root, "stopFadeMs", string.Empty, rules.StopFadeMs, 0, 10_000);
            rules.LoopHoldMs = DomFields.OptionalInt(root, "loopHoldMs", string.Empty, rules.LoopHoldMs, 1, 60_000);
            BJObject ui = DomFields.OptionalObject(root, "ui", string.Empty);
            if (ui != null)
            {
                for (int i = 0; i < ui.Count; i++)
                {
                    string key = ui.KeyAt(i);
                    int index = UiSounds.IndexOf(key);
                    if (index < 0)
                    {
                        if (trust == ContentTrust.Untrusted)
                        {
                            throw new ContentFormatException(DomFields.Path("ui", key), "unknown interface sound");
                        }

                        continue;
                    }

                    string sound = DomFields.AsString(ui.ValueAt(i), DomFields.Path("ui", key));
                    rules.Ui[index] = sound.Length > 0 ? sound : null;
                }
            }

            BJObject ambience = DomFields.OptionalObject(root, "ambience", string.Empty);
            if (ambience != null)
            {
                rules.Ambience = AmbienceFromDom(ambience, trust);
            }

            BJObject music = DomFields.OptionalObject(root, "music", string.Empty);
            if (music != null)
            {
                rules.Music = MusicRulesDom.FromDom(music, trust);
            }

            return rules;
        }

        private static BJObject AmbienceToDom(AmbienceRules a)
        {
            var dom = new BJObject();
            dom.Add("updateHz", a.UpdateHz);
            var area = new BJObject();
            area.Add("behind", a.Behind);
            area.Add("halfWidth", a.HalfWidth);
            dom.Add("area", area);
            dom.Add("highLand", a.HighLand);
            dom.Add("smoothMs", a.SmoothMs);
            dom.Add("topLoops", a.TopLoops);
            dom.Add("frameHz", a.FrameHz);
            var oneIn = new BJObject();
            oneIn.Add("birds", a.BirdsOneIn);
            oneIn.Add("seagulls", a.SeagullsOneIn);
            oneIn.Add("space", a.SpaceOneIn);
            dom.Add("oneIn", oneIn);
            var shield = new BJObject();
            AddSound(shield, "sound", a.Shield);
            AddSound(shield, "status", a.ShieldStatus);
            dom.Add("shield", shield);
            var war = new BJObject();
            AddSound(war, "sound", a.War);
            war.Add("from", a.WarFrom);
            war.Add("share", a.WarShare);
            dom.Add("war", war);
            dom.Add("defaultProfile", a.DefaultProfile);
            var profiles = new BJArray(a.Profiles.Count);
            foreach (AmbienceProfile p in a.Profiles)
            {
                var o = new BJObject();
                o.Add("id", p.Id);
                AddSound(o, "land", p.Land);
                AddSound(o, "coast", p.Coast);
                AddSound(o, "highLand", p.HighLand);
                AddSound(o, "sea", p.Sea);
                AddSound(o, "space", p.Space);
                AddSound(o, "birds", p.Birds);
                AddSound(o, "seagulls", p.Seagulls);
                AddSound(o, "spaceSpot", p.SpaceSpot);
                profiles.Add(o);
            }

            dom.Add("profiles", profiles);
            var worlds = new BJObject();
            var keys = new System.Collections.Generic.List<string>(a.Worlds.Keys);
            keys.Sort(StringComparer.Ordinal);
            foreach (string key in keys)
            {
                worlds.Add(key, a.Worlds[key]);
            }

            dom.Add("worlds", worlds);
            return dom;
        }

        private static void AddSound(BJObject dom, string key, string sound)
        {
            if (sound != null)
            {
                dom.Add(key, sound);
            }
        }

        private static AmbienceRules AmbienceFromDom(BJObject dom, ContentTrust trust)
        {
            const string path = "ambience";
            DomFields.CheckKeys(dom, path, trust, AmbienceKeys);
            var a = new AmbienceRules();
            a.UpdateHz = DomFields.OptionalInt(dom, "updateHz", path, a.UpdateHz, 1, 240);
            BJObject area = DomFields.OptionalObject(dom, "area", path);
            if (area != null)
            {
                string areaPath = DomFields.Path(path, "area");
                DomFields.CheckKeys(area, areaPath, trust, AreaKeys);
                a.Behind = DomFields.OptionalInt(area, "behind", areaPath, a.Behind, 1, 128);
                a.HalfWidth = DomFields.OptionalInt(area, "halfWidth", areaPath, a.HalfWidth, 1, 128);
            }

            a.HighLand = DomFields.OptionalInt(dom, "highLand", path, a.HighLand, 0, 4096);
            a.SmoothMs = DomFields.OptionalInt(dom, "smoothMs", path, a.SmoothMs, 0, 10_000);
            a.TopLoops = DomFields.OptionalInt(dom, "topLoops", path, a.TopLoops, 0, 5);
            a.FrameHz = DomFields.OptionalInt(dom, "frameHz", path, a.FrameHz, 1, 240);
            BJObject oneIn = DomFields.OptionalObject(dom, "oneIn", path);
            if (oneIn != null)
            {
                string oneInPath = DomFields.Path(path, "oneIn");
                DomFields.CheckKeys(oneIn, oneInPath, trust, OneInKeys);
                a.BirdsOneIn = DomFields.OptionalInt(oneIn, "birds", oneInPath, a.BirdsOneIn, 1, 1 << 20);
                a.SeagullsOneIn = DomFields.OptionalInt(oneIn, "seagulls", oneInPath, a.SeagullsOneIn, 1, 1 << 20);
                a.SpaceOneIn = DomFields.OptionalInt(oneIn, "space", oneInPath, a.SpaceOneIn, 1, 1 << 20);
            }

            BJObject shield = DomFields.OptionalObject(dom, "shield", path);
            a.Shield = null;
            a.ShieldStatus = null;
            if (shield != null)
            {
                string shieldPath = DomFields.Path(path, "shield");
                DomFields.CheckKeys(shield, shieldPath, trust, ShieldKeys);
                a.Shield = DomFields.OptionalString(shield, "sound", shieldPath, null);
                a.ShieldStatus = DomFields.OptionalString(shield, "status", shieldPath, null);
            }

            // A present section is the whole ambience: an omitted shield or war loop is off (the numbers keep their defaults).
            BJObject war = DomFields.OptionalObject(dom, "war", path);
            a.War = null;
            if (war != null)
            {
                string warPath = DomFields.Path(path, "war");
                DomFields.CheckKeys(war, warPath, trust, WarKeys);
                a.War = DomFields.OptionalString(war, "sound", warPath, null);
                a.WarFrom = DomFields.OptionalInt(war, "from", warPath, a.WarFrom, 1, 1000);
                a.WarShare = DomFields.OptionalInt(war, "share", warPath, a.WarShare, 1, 1000);
            }

            a.DefaultProfile = DomFields.OptionalString(dom, "defaultProfile", path, a.DefaultProfile);
            BJArray profiles = DomFields.OptionalArray(dom, "profiles", path);
            var ids = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; profiles != null && i < profiles.Count; i++)
            {
                string p = DomFields.Index(DomFields.Path(path, "profiles"), i);
                BJObject o = DomFields.AsObject(profiles[i], p);
                DomFields.CheckKeys(o, p, trust, ProfileKeys);
                var profile = new AmbienceProfile
                {
                    Id = DomFields.RequiredString(o, "id", p),
                    Land = DomFields.OptionalString(o, "land", p, null),
                    Coast = DomFields.OptionalString(o, "coast", p, null),
                    HighLand = DomFields.OptionalString(o, "highLand", p, null),
                    Sea = DomFields.OptionalString(o, "sea", p, null),
                    Space = DomFields.OptionalString(o, "space", p, null),
                    Birds = DomFields.OptionalString(o, "birds", p, null),
                    Seagulls = DomFields.OptionalString(o, "seagulls", p, null),
                    SpaceSpot = DomFields.OptionalString(o, "spaceSpot", p, null),
                };
                if (!ids.Add(profile.Id))
                {
                    throw new ContentFormatException(DomFields.Path(p, "id"), "\"" + profile.Id + "\" twice");
                }

                a.Profiles.Add(profile);
            }

            if (ids.Count > 0 && a.DefaultProfile != null && !ids.Contains(a.DefaultProfile))
            {
                throw new ContentFormatException(DomFields.Path(path, "defaultProfile"), "unknown profile \"" + a.DefaultProfile + "\"");
            }

            BJObject worlds = DomFields.OptionalObject(dom, "worlds", path);
            if (worlds != null)
            {
                for (int i = 0; i < worlds.Count; i++)
                {
                    string key = worlds.KeyAt(i);
                    string profile = DomFields.AsString(worlds.ValueAt(i), DomFields.Path(DomFields.Path(path, "worlds"), key));
                    if (!ids.Contains(profile))
                    {
                        throw new ContentFormatException(DomFields.Path(DomFields.Path(path, "worlds"), key), "unknown profile \"" + profile + "\"");
                    }

                    a.Worlds[key] = profile;
                }
            }

            return a;
        }

        /// <summary>Indented JSON.</summary>
        public static string ToJson(AudioRules value) => ContentJson.Write(ToDom(value));

        /// <summary>Reads JSON.</summary>
        public static AudioRules FromJson(string json, ContentTrust trust) => FromDom(ContentJson.Read(json, trust), trust);

        /// <summary>The baked file.</summary>
        public static byte[] ToBinary(AudioRules value) => ContentContainer.Encode(ToDom(value), Kind, FormatVersion);

        /// <summary>Reads the baked file.</summary>
        public static AudioRules FromBinary(ReadOnlySpan<byte> file, ContentTrust trust) => FromDom(ContentContainer.Decode(file, Kind, trust), trust);
    }
}
