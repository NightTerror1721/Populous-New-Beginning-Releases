using System;
using System.Collections.Generic;
using BinJson2;
using Populous.Data.Content;

namespace Populous.Data.AI
{
    /// <summary>
    /// Reads and writes <see cref="AiCharacterCatalog"/> (<c>populous.ai.characters</c> v1, FourCC <c>PAIC</c>):
    /// <c>characters[]</c> of <c>{ id, use: both|campaign|standard, extends?, traits { aggression … adaptability }, goals { Grow … GiveUp },
    /// tactics[], set[] { id, value }, doc?, awakening? { when[] (Attacked, Approached, ShamanSeen, Time, AllyAttacked,
    /// Script), at? (ticks, needed by Time), becomes? (a character id of the catalog) } }</c>. <c>extends</c> names an earlier character: its traits, goals and settings are
    /// copied first and the child's keys win (a setting by parameter id); <c>tactics</c> and <c>use</c> are taken from the
    /// child when given. Written back resolved (no <c>extends</c>). Parameter ids are checked when the AI starts.
    /// </summary>
    public static class AiCharacterCatalogSerializer
    {
        /// <summary>Format version.</summary>
        public const int FormatVersion = 1;

        /// <summary>Format name.</summary>
        public const string Format = "populous.ai.characters";

        /// <summary>Most settings, and most spells, one character may hold.</summary>
        public const int MaxSettings = 64;

        /// <summary>Binary container kind.</summary>
        public static readonly BJFourCC Kind = new BJFourCC("PAIC");

        private static readonly string[] RootKeys = { ContentDocument.FormatKey, ContentDocument.VersionKey, "characters" };
        private static readonly string[] CharacterKeys = { "id", "use", "extends", "traits", "goals", "tactics", "spells", "set", "doc", "awakening" };
        private static readonly string[] AwakeningKeys = { "when", "at", "becomes" };
        private static readonly string[] TriggerNames = { "Attacked", "Approached", "ShamanSeen", "Time", "AllyAttacked", "Script" };
        private static readonly string[] SettingKeys = { "id", "value" };
        private static readonly string[] UseNames = { "both", "campaign", "standard" };
        private static readonly string[] TraitNames =
        {
            "aggression", "caution", "cunning", "expansion", "faith", "magic", "patience", "cohesion", "vengefulness", "adaptability",
        };

        private static readonly string[] GoalNames = { "Grow", "Expand", "Tech", "Defend", "Harass", "Attack", "Convert", "TerrainWar", "Turtle", "GiveUp" };

        /// <summary>The DOM of <paramref name="value"/> (resolved: no <c>extends</c>, every trait written, goals only when not 100).</summary>
        public static BJObject ToDom(AiCharacterCatalog value)
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            BJObject root = ContentDocument.NewRoot(Format, FormatVersion);
            var characters = new BJArray(value.Count);
            for (int i = 0; i < value.Count; i++)
            {
                AiCharacter character = value[i];
                var dom = new BJObject();
                dom.Add("id", character.Id);
                dom.Add("use", UseNames[(int)character.Use]);
                if (character.Doc.Length > 0)
                {
                    dom.Add("doc", character.Doc);
                }

                var traits = new BJObject();
                for (int t = 0; t < AiCharacter.TraitCount; t++)
                {
                    traits.Add(TraitNames[t], character.Trait((AiTrait)t));
                }

                dom.Add("traits", traits);
                var goals = new BJObject();
                for (int g = 0; g < AiCharacter.GoalCount; g++)
                {
                    if (character.GoalWeight((AiGoal)g) != AiCharacter.NeutralGoal)
                    {
                        goals.Add(GoalNames[g], character.GoalWeight((AiGoal)g));
                    }
                }

                dom.Add("goals", goals);
                var tactics = new BJArray(character.TacticCount);
                for (int t = 0; t < character.TacticCount; t++)
                {
                    tactics.Add(character.TacticAt(t));
                }

                dom.Add("tactics", tactics);
                if (character.SpellCount > 0)
                {
                    var spells = new BJObject();
                    for (int s = 0; s < character.SpellCount; s++)
                    {
                        spells.Add(character.SpellAt(s).Spell, character.SpellAt(s).Percent);
                    }

                    dom.Add("spells", spells);
                }

                var set = new BJArray(character.SettingCount);
                for (int s = 0; s < character.SettingCount; s++)
                {
                    var setting = new BJObject();
                    setting.Add("id", character.SettingAt(s).Id);
                    setting.Add("value", character.SettingAt(s).Value);
                    set.Add(setting);
                }

                dom.Add("set", set);
                if (character.Awakening != null)
                {
                    dom.Add("awakening", AwakeningDom(character.Awakening));
                }

                characters.Add(dom);
            }

            root.Add("characters", characters);
            return root;
        }

        /// <summary>Reads a catalog from its DOM.</summary>
        /// <exception cref="ContentFormatException">Malformed content.</exception>
        public static AiCharacterCatalog FromDom(BJObject root, ContentTrust trust)
        {
            if (root == null)
            {
                throw new ArgumentNullException(nameof(root));
            }

            ContentDocument.ReadVersion(root, Format, FormatVersion);
            DomFields.CheckKeys(root, string.Empty, trust, RootKeys);
            BJArray array = DomFields.RequiredArray(root, "characters", string.Empty);
            var list = new List<AiCharacter>(array.Count);
            for (int i = 0; i < array.Count; i++)
            {
                string path = DomFields.Index("characters", i);
                BJObject dom = DomFields.AsObject(array[i], path);
                DomFields.CheckKeys(dom, path, trust, CharacterKeys);
                string id = DomFields.RequiredString(dom, "id", path);
                if (Find(list, id) != null)
                {
                    throw new ContentFormatException(DomFields.Path(path, "id"), "duplicate character \"" + id + "\"");
                }

                AiCharacter parent = null;
                string extends = DomFields.OptionalString(dom, "extends", path, null);
                if (extends != null)
                {
                    parent = Find(list, extends);
                    if (parent == null)
                    {
                        throw new ContentFormatException(DomFields.Path(path, "extends"), "\"" + extends + "\" is not an earlier character");
                    }
                }

                list.Add(Read(dom, path, id, parent, trust));
            }

            for (int i = 0; i < list.Count; i++)
            {
                string becomes = list[i].Awakening?.Becomes;
                if (becomes != null && Find(list, becomes) == null)
                {
                    throw new ContentFormatException(DomFields.Path(DomFields.Index("characters", i), "awakening"), "becomes \"" + becomes + "\": no such character");
                }
            }

            return new AiCharacterCatalog(list);
        }

        /// <summary>Indented JSON.</summary>
        public static string ToJson(AiCharacterCatalog value) => ContentJson.Write(ToDom(value));

        /// <summary>Reads JSON.</summary>
        public static AiCharacterCatalog FromJson(string json, ContentTrust trust) => FromDom(ContentJson.Read(json, trust), trust);

        /// <summary>The baked container.</summary>
        public static byte[] ToBinary(AiCharacterCatalog value) => ContentContainer.Encode(ToDom(value), Kind, FormatVersion);

        /// <summary>Reads the baked container.</summary>
        public static AiCharacterCatalog FromBinary(ReadOnlySpan<byte> file, ContentTrust trust) =>
            FromDom(ContentContainer.Decode(file, Kind, trust), trust);

        private static AiCharacter Find(List<AiCharacter> list, string id)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i].Id, id, StringComparison.Ordinal))
                {
                    return list[i];
                }
            }

            return null;
        }

        private static AiCharacter Read(BJObject dom, string path, string id, AiCharacter parent, ContentTrust trust)
        {
            var traits = new int[AiCharacter.TraitCount];
            var goals = new int[AiCharacter.GoalCount];
            for (int t = 0; t < traits.Length; t++)
            {
                traits[t] = AiCharacter.NeutralTrait;
                if (parent != null)
                {
                    traits[t] = parent.Trait((AiTrait)t);
                }
            }

            for (int g = 0; g < goals.Length; g++)
            {
                goals[g] = AiCharacter.NeutralGoal;
                if (parent != null)
                {
                    goals[g] = parent.GoalWeight((AiGoal)g);
                }
            }

            ReadNamed(dom, "traits", path, TraitNames, traits, 0, 100);
            ReadNamed(dom, "goals", path, GoalNames, goals, 0, 1000);
            AiCharacterUse use = parent?.Use ?? AiCharacterUse.Both;
            string useName = DomFields.OptionalString(dom, "use", path, null);
            if (useName != null)
            {
                int index = Array.IndexOf(UseNames, useName);
                if (index < 0)
                {
                    throw new ContentFormatException(DomFields.Path(path, "use"), "expected " + string.Join(", ", UseNames));
                }

                use = (AiCharacterUse)index;
            }

            return new AiCharacter(id, use, traits, goals, ReadTactics(dom, path, parent), ReadSettings(dom, path, parent, trust),
                DomFields.OptionalString(dom, "doc", path, parent?.Doc), ReadAwakening(dom, path, parent, trust), ReadSpells(dom, path, parent));
        }

        private static BJObject AwakeningDom(AiAwakening awakening)
        {
            var dom = new BJObject();
            var when = new BJArray();
            for (int t = 0; t < TriggerNames.Length; t++)
            {
                if (((int)awakening.When & (1 << t)) != 0)
                {
                    when.Add(TriggerNames[t]);
                }
            }

            dom.Add("when", when);
            if (awakening.AtTick > 0)
            {
                dom.Add("at", (int)awakening.AtTick);
            }

            if (awakening.Becomes != null)
            {
                dom.Add("becomes", awakening.Becomes);
            }

            return dom;
        }

        private static AiAwakening ReadAwakening(BJObject dom, string path, AiCharacter parent, ContentTrust trust)
        {
            BJObject awakening = DomFields.OptionalObject(dom, "awakening", path);
            if (awakening == null)
            {
                return parent?.Awakening;
            }

            string awakePath = DomFields.Path(path, "awakening");
            DomFields.CheckKeys(awakening, awakePath, trust, AwakeningKeys);
            BJArray when = DomFields.RequiredArray(awakening, "when", awakePath);
            var triggers = AiAwakenTrigger.None;
            for (int i = 0; i < when.Count; i++)
            {
                string triggerPath = DomFields.Index(DomFields.Path(awakePath, "when"), i);
                int index = Array.IndexOf(TriggerNames, DomFields.AsString(when[i], triggerPath));
                if (index < 0)
                {
                    throw new ContentFormatException(triggerPath, "expected one of " + string.Join(", ", TriggerNames));
                }

                triggers |= (AiAwakenTrigger)(1 << index);
            }

            long at = DomFields.OptionalInt(awakening, "at", awakePath, 0);
            if (at < 0 || ((triggers & AiAwakenTrigger.Time) != 0 && at == 0))
            {
                throw new ContentFormatException(DomFields.Path(awakePath, "at"), "the Time trigger needs a tick above 0");
            }

            return new AiAwakening(triggers, at, DomFields.OptionalString(awakening, "becomes", awakePath, null));
        }

        private static void ReadNamed(BJObject dom, string key, string path, string[] names, int[] into, int min, int max)
        {
            BJObject values = DomFields.OptionalObject(dom, key, path);
            if (values == null)
            {
                return;
            }

            string valuesPath = DomFields.Path(path, key);
            foreach (KeyValuePair<string, BJValue> entry in values)
            {
                int index = Array.IndexOf(names, entry.Key);
                if (index < 0)
                {
                    throw new ContentFormatException(DomFields.Path(valuesPath, entry.Key), "expected one of " + string.Join(", ", names));
                }

                into[index] = DomFields.InRange(DomFields.AsInt(entry.Value, DomFields.Path(valuesPath, entry.Key)), min, max,
                    DomFields.Path(valuesPath, entry.Key));
            }
        }

        private static List<string> ReadTactics(BJObject dom, string path, AiCharacter parent)
        {
            var tactics = new List<string>();
            BJArray array = DomFields.OptionalArray(dom, "tactics", path);
            if (array == null)
            {
                for (int i = 0; parent != null && i < parent.TacticCount; i++)
                {
                    tactics.Add(parent.TacticAt(i));
                }

                return tactics;
            }

            for (int i = 0; i < array.Count; i++)
            {
                tactics.Add(DomFields.AsString(array[i], DomFields.Index(DomFields.Path(path, "tactics"), i)));
            }

            return tactics;
        }

        // Of the parent's, those it does not give itself. Which spells there are is the match's business: one it has not is not used.
        private static List<AiSpellWeight> ReadSpells(BJObject dom, string path, AiCharacter parent)
        {
            var spells = new List<AiSpellWeight>();
            for (int i = 0; parent != null && i < parent.SpellCount; i++)
            {
                spells.Add(parent.SpellAt(i));
            }

            BJObject values = DomFields.OptionalObject(dom, "spells", path);
            if (values == null)
            {
                return spells;
            }

            string valuesPath = DomFields.Path(path, "spells");
            foreach (KeyValuePair<string, BJValue> entry in values)
            {
                string spellPath = DomFields.Path(valuesPath, entry.Key);
                var weight = new AiSpellWeight(entry.Key, DomFields.InRange(DomFields.AsInt(entry.Value, spellPath), 0, AiSpellWeight.Max, spellPath));
                int at = spells.FindIndex(s => s.Spell == weight.Spell);
                if (at >= 0)
                {
                    spells[at] = weight;
                }
                else
                {
                    spells.Add(weight);
                }
            }

            if (spells.Count > MaxSettings)
            {
                throw new ContentFormatException(valuesPath, "at most " + MaxSettings + " spells");
            }

            return spells;
        }

        private static List<AiOpeningSetting> ReadSettings(BJObject dom, string path, AiCharacter parent, ContentTrust trust)
        {
            var settings = new List<AiOpeningSetting>();
            for (int i = 0; parent != null && i < parent.SettingCount; i++)
            {
                settings.Add(parent.SettingAt(i));
            }

            BJArray set = DomFields.OptionalArray(dom, "set", path);
            for (int i = 0; set != null && i < set.Count; i++)
            {
                string setPath = DomFields.Index(DomFields.Path(path, "set"), i);
                BJObject setting = DomFields.AsObject(set[i], setPath);
                DomFields.CheckKeys(setting, setPath, trust, SettingKeys);
                var value = new AiOpeningSetting(DomFields.RequiredString(setting, "id", setPath), DomFields.RequiredInt(setting, "value", setPath));
                int at = settings.FindIndex(s => s.Id == value.Id);
                if (at >= 0)
                {
                    settings[at] = value;
                }
                else
                {
                    settings.Add(value);
                }
            }

            if (settings.Count > MaxSettings)
            {
                throw new ContentFormatException(DomFields.Path(path, "set"), "at most " + MaxSettings + " settings");
            }

            return settings;
        }
    }
}
