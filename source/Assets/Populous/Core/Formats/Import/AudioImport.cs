using System;
using System.Collections.Generic;
using System.Text;
using Populous.Data.Audio;
using Populous.Formats.Audio;

namespace Populous.Formats.Import
{
    /// <summary>
    /// Imports the original audio once and classified (plan F14.1): every sample of <c>Soundd2.sdt</c> and
    /// <c>POPfightnew.sdt</c> as WAV, the 1.5's extra voices and OGG music as copies, and one <see cref="SoundDefinition"/> per
    /// sound id of the original's table plus the 4 voices the 1.5 added. Names come from the 1.5
    /// (<see cref="OriginalSoundNames"/>); numbers (volume, priority, jitter, owner filter) from the original's table; clips
    /// from the 1.5's <c>sounds.txt</c> when it lists any (Krampus's reference: it fixes the original's swapped zoom and
    /// message samples), else from the original's table. Pure: no file access.
    /// </summary>
    public static class AudioImport
    {
        /// <summary>Prefix of the original sounds' ids.</summary>
        public const string IdPrefix = "original/";

        /// <summary>Clip folder of the main bank.</summary>
        public const string SfxFolder = "original/sfx/";

        /// <summary>Clip folder of the fight bank.</summary>
        public const string FightFolder = "original/fight/";

        /// <summary>Clip folder of the 1.5's extra voices.</summary>
        public const string Voices15Folder = "original/voices15/";

        /// <summary>Clip folder of the 1.5's OGG music.</summary>
        public const string MusicFolder = "original/music/";

        /// <summary>The exclusive group of the shaman's spell voices.</summary>
        public const string ShamanSpellVoiceGroup = "shaman-spell-voice";

        /// <summary>The de-dupe of fixed sounds, ms.</summary>
        public const int FixedCooldownMs = 250;

        // Sounds that loop while their source lasts (or started and stopped by their owner) [P for the swirls]. The whirlwind's
        // wind is not one: a new clip each time the last ends; the discovery stages are one-shots.
        private static readonly HashSet<string> Loops = new HashSet<string>(StringComparer.Ordinal)
        {
            "LAND_AMB_LOOP", "COAST_AMB_LOOP", "HIGH_LAND_AMB_LOOP", "SEA_AMB_LOOP", "SPACE_AMB_LOOP", "HELLLAND_AMB_LOOP",
            "HELLCOAST_AMB_LOOP", "HELLHIGH_LAND_AMB_LOOP", "HELLSEA_AMB_LOOP", "ICESEA_AMB_LOOP", "WAR_LOOP", "SHIELD",
            "BALLOON_RIDE", "BOAT_RIDE", "BLDG_ONFIRE", "VOLCANO_FIRE", "GUARD_POST", "TWEETS",
            "SP_ERODE", "SP_QUAKE", "SP_VOLC_START", "SHAMKILL_SWIRL", "SHAMDIE_SWIRL",
        };

        // Interface sounds: bus UI, fixed.
        private static readonly HashSet<string> Interface = new HashSet<string>(StringComparer.Ordinal)
        {
            "BLDG_STAMP", "NOBLDG_STAMP", "BLDG_ROTATE", "CMD_MENU_POPUP", "CMD_MENU_HILITE", "SELECT_CMD", "ACCEPT_CMD", "DO_CMDS",
            "BLDG_MENU_POPUP", "BLDG_MENU_SPIN", "SELECT_BLDG", "PLACE_BLDG", "SELECT_PEEP", "SNAPSHOT", "GUI_CLICK", "OPT_HILITE",
            "OPT_SELECT", "PORTAL_GLOW", "TREE_GLOW", "BUILDING_GLOW", "CONFIRM", "PAGETURN", "ZOOMIN", "ZOOMOUT", "DISCOVERY",
            "DISCOVERY_START", "DISCOVERY_END", "SPELL_CLICK", "DISCOBLDG", "DISCOBLDG_START", "DISCOBLDG_END", "DISCOBLDG_CIRC",
            "SHAMKILL_SWIRL", "SHAMDIE_SWIRL", "PLANET_WOOSH", "BOOKMARK_SET", "BOOKMARK_GOTO", "CLICK", "NEWPLAYER", "INFO_DROP",
            "INFO_BOUNCE",
        };

        // Other fixed sounds (no position).
        private static readonly HashSet<string> FixedOthers = new HashSet<string>(StringComparer.Ordinal)
        {
            "FIGHT_ALARM", "WAR_LOOP", "SHIELD", "SPOT_AMBIENT", "SPOT_AMBIENT2", "SPOT_AMBIENT3", "SEAGULL_AMBIENT", "SPACE_AMB", "SHAMAN_RETURN",
        };

        // People and shaman voices.
        private static readonly HashSet<string> VoiceNames = new HashSet<string>(StringComparer.Ordinal)
        {
            "LAND_OOF", "SHAMAN_DIE", "DIE", "DROWN", "OH", "FOOTSTEP", "SHAM_SELECTED", "SHAM_AFFIRM", "SCREAM", "GRUNT", "CHARGE1",
            "CHARGE2", "CHARGE3", "CHARGE99", "FLESH_OUCH", "PREACH", "ONFIRE", "HEADPRAY", "ESCREAM", "ESHAMAN_DIE", "ENEMY_PREACH",
            "INTO_AIR", "INTO_WWIND", "NOCANDO", "SHAM_NOCANDO", "SHAMAN_RETURN",
        };

        // Own ↔ other perspective (D7): the own sound plays the other's clips when the source is not the local player's.
        private static readonly (string Own, string Other)[] Perspectives =
        {
            ("SHAMAN_DIE", "ESHAMAN_DIE"), ("SCREAM", "ESCREAM"), ("PREACH", "ENEMY_PREACH"),
        };

        /// <summary>Runs the import.</summary>
        /// <exception cref="Binary.OriginalFormatException">A source file does not have the expected shape.</exception>
        public static AudioImportResult Import(AudioImportSources sources)
        {
            if (sources == null)
            {
                throw new ArgumentNullException(nameof(sources));
            }

            var warnings = new List<string>();
            OriginalSoundRecord[] table = OriginalSoundTable.Read(sources.Executable);
            SoundBank main = SoundBankReader.Read(sources.MainBank, "Soundd2.sdt");
            SoundBank fight = SoundBankReader.Read(sources.FightBank, "POPfightnew.sdt");
            SoundEventList events = SoundEventList.Parse(sources.SoundsTxt);

            var clips = new List<ImportedClip>();
            var loops = new List<ClipLoop>();
            string[] mainKeys = AddBank(main, SfxFolder, 3, clips, loops);
            string[] fightKeys = AddBank(fight, FightFolder, 2, clips, loops);

            // The 1.5 names its files "<bank index>_<name>.wav" (both banks) or by name (its extra voices).
            var byFile = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            MapFiles(main, mainKeys, byFile, warnings);
            MapFiles(fight, fightKeys, byFile, warnings);
            var folder = new HashSet<string>(sources.SoundFolderFiles ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
            foreach (string file in SortedOrdinal(folder))
            {
                string stem = StemOf(file);
                if (file.EndsWith(".ogg", StringComparison.OrdinalIgnoreCase))
                {
                    clips.Add(new ImportedClip(MusicFolder + Clean(stem), ".ogg", null, file));
                }
                else if (file.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) && !StartsWithDigit(stem))
                {
                    string key = Voices15Folder + Clean(stem);
                    clips.Add(new ImportedClip(key, ".wav", null, file));
                    byFile[file] = key;
                }
            }

            var definitions = new List<SoundDefinition>();
            var byName = new Dictionary<string, SoundDefinition>(StringComparer.Ordinal);
            for (int id15 = 0; id15 <= OriginalSoundNames.Last15; id15++)
            {
                string name = OriginalSoundNames.NameOf15(id15);
                if (name == null)
                {
                    continue;
                }

                int popTb = PopTbIdOf(id15);
                OriginalSoundRecord record = table[popTb >= 0 ? popTb : PopTbIdOf(StandInFor(id15))];
                var sound = new SoundDefinition
                {
                    Id = IdOf(name),
                    Original = popTb,
                    Clips = ClipsOf(name, record, events, byFile, mainKeys, fightKeys, warnings),
                    Volume = Math.Min(record.Volume, SoundDefinition.MaxVolume),
                    Priority = record.Priority,
                    PitchJitter = Math.Min(record.PitchJitter, SoundDefinition.MaxPitchJitter),
                    OwnerFilter = record.OwnerFilter < 0 ? -1 : record.OwnerFilter,
                };
                Classify(name, sound);
                definitions.Add(sound);
                byName[name] = sound;
            }

            LinkPerspectives(byName);
            clips.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));
            for (int i = 1; i < clips.Count; i++)
            {
                if (string.Equals(clips[i - 1].Key, clips[i].Key, StringComparison.OrdinalIgnoreCase))
                {
                    warnings.Add("two files give the clip key " + clips[i].Key + " (" + (clips[i - 1].SourceFile ?? "bank") + ", " + (clips[i].SourceFile ?? "bank") + "): the second is dropped");
                    clips.RemoveAt(i--);
                }
            }

            return new AudioImportResult(new SoundSet(definitions, loops), clips, warnings);
        }

        /// <summary>Our id of 1.5 name <paramref name="name"/>: "original/" + kebab case ("SHAM_BLAST" → "original/sham-blast").</summary>
        public static string IdOf(string name) => IdPrefix + name.ToLowerInvariant().Replace('_', '-');

        // The original's id of a 1.5 id, or −1 for the 1.5's own additions (0x88, 0x89, 0xa0, 0xa1, 0xa2).
        private static int PopTbIdOf(int id15)
        {
            if (id15 <= 0x87)
            {
                return id15;
            }

            if (id15 >= 0x8a && id15 <= 0x9f)
            {
                return id15 - 2;
            }

            return id15 >= 0xa3 ? id15 - 5 : -1;
        }

        // The 1.5's added voices take the numbers of the shaman's other spell voices (0x87 SHAM_SHIELD, 0x9f ESHAM_SHIELD).
        private static int StandInFor(int id15) => id15 < 0x90 ? 0x87 : 0x9f;

        private static string[] AddBank(SoundBank bank, string folder, int digits, List<ImportedClip> clips, List<ClipLoop> loops)
        {
            var keys = new string[bank.Count];
            for (int i = 0; i < bank.Count; i++)
            {
                SoundBankEntry e = bank[i];
                keys[i] = folder + i.ToString("D" + digits, System.Globalization.CultureInfo.InvariantCulture) + "_" + Clean(e.Name);
                clips.Add(new ImportedClip(keys[i], ".wav", WaveFile.Pcm16(bank.Samples(i), e.Rate, e.Channels), null));
                if (e.HasLoopPoints)
                {
                    int frame = 2 * e.Channels; // loop points are bytes; a frame is 2 bytes per channel
                    loops.Add(new ClipLoop(keys[i], e.LoopStart / frame, e.LoopEnd / frame));
                }
            }

            return keys;
        }

        private static void MapFiles(SoundBank bank, string[] keys, Dictionary<string, string> byFile, List<string> warnings)
        {
            for (int i = 0; i < bank.Count; i++)
            {
                string file = i.ToString(System.Globalization.CultureInfo.InvariantCulture) + "_" + bank[i].Name + ".wav";
                if (byFile.ContainsKey(file))
                {
                    warnings.Add("1.5 file name " + file + " fits two banks; " + byFile[file] + " kept");
                    continue;
                }

                byFile[file] = keys[i];
            }
        }

        private static string[] ClipsOf(string name, in OriginalSoundRecord record, SoundEventList events, Dictionary<string, string> byFile,
            string[] mainKeys, string[] fightKeys, List<string> warnings)
        {
            var clips = new List<string>();
            IReadOnlyList<string> files = FilesOf(name, events);
            if (files != null)
            {
                for (int i = 0; i < files.Count; i++)
                {
                    if (!byFile.TryGetValue(files[i], out string key))
                    {
                        warnings.Add(name + ": sounds.txt names " + files[i] + ", which is not in the install; skipped");
                    }
                    else if (!clips.Contains(key))
                    {
                        clips.Add(key);
                    }
                }
            }

            if (clips.Count == 0 && record.HasSamples)
            {
                string[] keys = record.Bank == OriginalSoundRecord.FightBank ? fightKeys : mainKeys;
                for (int i = 0; i < record.Count && record.FirstSample - 1 + i < keys.Length; i++)
                {
                    clips.Add(keys[record.FirstSample - 1 + i]);
                }
            }

            return clips.ToArray();
        }

        private static IReadOnlyList<string> FilesOf(string name, SoundEventList events)
        {
            for (int i = 0; i < events.Keys.Count; i++)
            {
                string key = events.Keys[i];
                if (OriginalSoundNames.Canonical(key) == name && events.TryGet(key, out IReadOnlyList<string> files) && files.Count > 0)
                {
                    return files;
                }
            }

            return null;
        }

        private static void Classify(string name, SoundDefinition sound)
        {
            bool ambience = name.EndsWith("_AMB_LOOP", StringComparison.Ordinal) || name.StartsWith("SPOT_AMBIENT", StringComparison.Ordinal)
                || name == "SEAGULL_AMBIENT" || name == "SPACE_AMB";
            bool shamanSpell = (name.StartsWith("SHAM_", StringComparison.Ordinal) || name.StartsWith("ESHAM_", StringComparison.Ordinal))
                && name != "SHAM_SELECTED" && name != "SHAM_AFFIRM" && name != "SHAM_NOCANDO";
            sound.Bus = Interface.Contains(name) ? SoundBus.Ui
                : ambience ? SoundBus.Ambience
                : VoiceNames.Contains(name) || shamanSpell ? SoundBus.Voices
                : SoundBus.Effects;
            sound.Space = Interface.Contains(name) || FixedOthers.Contains(name) || ambience ? SoundSpace.Fixed : SoundSpace.Positional;
            sound.Loop = Loops.Contains(name);
            sound.CooldownMs = sound.Space == SoundSpace.Fixed && !sound.Loop ? FixedCooldownMs : 0;
            if (shamanSpell && name.StartsWith("SHAM_", StringComparison.Ordinal))
            {
                sound.ExclusiveGroup = ShamanSpellVoiceGroup;
            }

            sound.OwnShamanAlwaysAudible = name == "SHAM_AFFIRM";
        }

        private static void LinkPerspectives(Dictionary<string, SoundDefinition> byName)
        {
            foreach (KeyValuePair<string, SoundDefinition> pair in byName)
            {
                if (pair.Key.StartsWith("SHAM_", StringComparison.Ordinal) && byName.TryGetValue("E" + pair.Key, out SoundDefinition other))
                {
                    pair.Value.OtherClips = (string[])other.Clips.Clone();
                }
            }

            for (int i = 0; i < Perspectives.Length; i++)
            {
                if (byName.TryGetValue(Perspectives[i].Own, out SoundDefinition own) && byName.TryGetValue(Perspectives[i].Other, out SoundDefinition other))
                {
                    own.OtherClips = (string[])other.Clips.Clone();
                }
            }
        }

        private static string StemOf(string file)
        {
            int dot = file.LastIndexOf('.');
            return dot < 0 ? file : file.Substring(0, dot);
        }

        private static bool StartsWithDigit(string stem) => stem.Length > 0 && stem[0] >= '0' && stem[0] <= '9';

        // A file-system- and key-safe name: letters, digits, '_' and '-' kept, the rest '_'.
        private static string Clean(string name)
        {
            var text = new StringBuilder(name.Length);
            for (int i = 0; i < name.Length; i++)
            {
                char c = name[i];
                bool ok = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_' || c == '-';
                text.Append(ok ? c : '_');
            }

            return text.Length == 0 ? "_" : text.ToString();
        }

        private static List<string> SortedOrdinal(IEnumerable<string> values)
        {
            var list = new List<string>(values);
            list.Sort(StringComparer.Ordinal);
            return list;
        }
    }
}
