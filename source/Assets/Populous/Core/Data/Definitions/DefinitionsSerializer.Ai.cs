using System;
using BinJson2;
using Populous.Data.Content;

namespace Populous.Data.Definitions
{
    // Version 10 (plan F15.3): the optional `ai` block of units, buildings, spells and vehicles (AiTraits).
    public static partial class DefinitionsSerializer
    {
        private static readonly string[] AiKeys = { "roles", "value", "threat", "range", "targets", "counters", "tier", "spellRole", "danger", "effect", "terrain" };
        private static readonly string[] AiDangerKeys = { "radius", "turns", "ownUnits", "ownBuildings" };
        private static readonly string[] AiEffectKeys = { "radius", "unitDamage", "kills", "buildingDamage", "takes", "minTargets", "copies", "hitBuildingDamage",
            "coreRadius", "coreBuildingDamage" };
        private static readonly string[] AiListKeys = { "units", "buildings", "spells", "vehicles" };
        private static readonly string[] AiRoleNames =
            { "economy", "housing", "training", "military", "defence", "transport", "area-damage", "conversion", "terrain", "utility", "worship" };
        private static readonly string[] AiTargetNames = { "units", "buildings", "shaman", "terrain" };
        private static readonly string[] AiSpellRoleNames = { "none", "release", "opener", "support", "buff", "route", "economy", "endgame" };
        private static readonly string[] AiTerrainUseNames = { "bridge", "pass", "cut", "swamp", "flatten", "raise" };

        // The `ai` blocks of every list, by kind and id.
        private static AiTraitsTable AiFromDom(BJObject root, ContentTrust trust)
        {
            var table = new AiTraitsTable();
            for (int kind = 0; kind < AiListKeys.Length; kind++)
            {
                BJArray list = DomFields.OptionalArray(root, AiListKeys[kind], string.Empty);
                for (int i = 0; list != null && i < list.Count; i++)
                {
                    string path = DomFields.Index(AiListKeys[kind], i);
                    BJObject entry = DomFields.AsObject(list[i], path);
                    BJObject dom = DomFields.OptionalObject(entry, "ai", path);
                    if (dom != null)
                    {
                        string aiPath = DomFields.Path(path, "ai");
                        AiTraits traits = Wrap(aiPath, () => AiTraitsFromDom(dom, aiPath, trust));
                        table.Set((AiContentKind)kind, DomFields.RequiredString(entry, "id", path), traits);
                    }
                }
            }

            return table.Count == 0 ? AiTraitsTable.Empty : table;
        }

        private static AiTraits AiTraitsFromDom(BJObject dom, string path, ContentTrust trust)
        {
            DomFields.CheckKeys(dom, path, trust, AiKeys);
            BJObject dangerDom = DomFields.OptionalObject(dom, "danger", path);
            var danger = default(AiDangerZone);
            if (dangerDom != null)
            {
                string dangerPath = DomFields.Path(path, "danger");
                DomFields.CheckKeys(dangerDom, dangerPath, trust, AiDangerKeys);
                danger = new AiDangerZone(
                    DomFields.OptionalInt(dangerDom, "radius", dangerPath, 0, 0, int.MaxValue),
                    DomFields.OptionalInt(dangerDom, "turns", dangerPath, 0, 0, int.MaxValue),
                    DomFields.OptionalBool(dangerDom, "ownUnits", dangerPath, false),
                    DomFields.OptionalBool(dangerDom, "ownBuildings", dangerPath, false));
            }

            BJObject effectDom = DomFields.OptionalObject(dom, "effect", path);
            var effect = default(AiSpellEffect);
            if (effectDom != null)
            {
                string effectPath = DomFields.Path(path, "effect");
                DomFields.CheckKeys(effectDom, effectPath, trust, AiEffectKeys);
                effect = new AiSpellEffect(
                    DomFields.OptionalInt(effectDom, "radius", effectPath, 0, 0, int.MaxValue),
                    DomFields.OptionalInt(effectDom, "unitDamage", effectPath, 0, 0, int.MaxValue),
                    DomFields.OptionalInt(effectDom, "kills", effectPath, 0, 0, int.MaxValue),
                    DomFields.OptionalInt(effectDom, "buildingDamage", effectPath, 0, 0, 100),
                    DomFields.OptionalInt(effectDom, "takes", effectPath, 0, 0, int.MaxValue),
                    DomFields.OptionalInt(effectDom, "minTargets", effectPath, 0, 0, int.MaxValue),
                    DomFields.OptionalInt(effectDom, "copies", effectPath, 0, 0, int.MaxValue),
                    DomFields.OptionalInt(effectDom, "hitBuildingDamage", effectPath, 0, 0, 100),
                    DomFields.OptionalInt(effectDom, "coreRadius", effectPath, 0, 0, int.MaxValue),
                    DomFields.OptionalInt(effectDom, "coreBuildingDamage", effectPath, 0, 0, 100));
            }

            string role = DomFields.OptionalString(dom, "spellRole", path, "none");
            int spellRole = Array.IndexOf(AiSpellRoleNames, role);
            if (spellRole < 0)
            {
                throw new ContentFormatException(DomFields.Path(path, "spellRole"), "unknown spell role \"" + role + "\"");
            }

            return new AiTraits(
                (AiRoles)Flags(dom, "roles", path, name => NameBit(AiRoleNames, name, "AI role")),
                DomFields.OptionalInt(dom, "value", path, 0, 0, int.MaxValue),
                DomFields.OptionalInt(dom, "threat", path, 0, 0, int.MaxValue),
                DomFields.OptionalInt(dom, "range", path, 0, 0, int.MaxValue),
                (AiTargetKinds)Flags(dom, "targets", path, name => NameBit(AiTargetNames, name, "AI target")),
                DomFields.OptionalArray(dom, "counters", path) == null ? null : Strings(dom, "counters", path),
                DomFields.OptionalInt(dom, "tier", path, 0, 0, AiTraits.MaxTier),
                (AiSpellRole)spellRole,
                danger,
                effect,
                (AiTerrainUses)Flags(dom, "terrain", path, name => NameBit(AiTerrainUseNames, name, "AI terrain use")));
        }

        // Writes each definition's `ai` block into the lists `root` already holds.
        private static void AiToDom(BJObject root, AiTraitsTable table)
        {
            if (table.Count == 0)
            {
                return;
            }

            for (int kind = 0; kind < AiListKeys.Length; kind++)
            {
                if (!root.TryGetArray(AiListKeys[kind], out BJArray list))
                {
                    continue;
                }

                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i].TryGetObject(out BJObject entry) && entry.TryGetValue("id", out BJValue id)
                        && table.Has((AiContentKind)kind, id.AsString()))
                    {
                        entry.Add("ai", AiTraitsToDom(table.For((AiContentKind)kind, id.AsString())));
                    }
                }
            }
        }

        private static BJObject AiTraitsToDom(AiTraits traits)
        {
            var dom = new BJObject();
            if (traits.Roles != AiRoles.None)
            {
                dom.Add("roles", Names(BitNames(AiRoleNames, (int)traits.Roles)));
            }

            AddIfNotZero(dom, "value", traits.Value);
            AddIfNotZero(dom, "threat", traits.Threat);
            AddIfNotZero(dom, "range", traits.RangeCells);
            if (traits.Targets != AiTargetKinds.None)
            {
                dom.Add("targets", Names(BitNames(AiTargetNames, (int)traits.Targets)));
            }

            if (traits.Counters.Count > 0)
            {
                var counters = new string[traits.Counters.Count];
                for (int i = 0; i < counters.Length; i++)
                {
                    counters[i] = traits.Counters[i];
                }

                dom.Add("counters", Names(counters));
            }

            AddIfNotZero(dom, "tier", traits.Tier);
            if (traits.SpellRole != AiSpellRole.None)
            {
                dom.Add("spellRole", AiSpellRoleNames[(int)traits.SpellRole]);
            }

            if (!traits.Danger.Equals(default(AiDangerZone)))
            {
                var danger = new BJObject();
                danger.Add("radius", traits.Danger.RadiusCells);
                danger.Add("turns", traits.Danger.Turns);
                danger.Add("ownUnits", traits.Danger.HitsOwnUnits);
                danger.Add("ownBuildings", traits.Danger.HitsOwnBuildings);
                dom.Add("danger", danger);
            }

            if (!traits.Effect.IsNone)
            {
                var effect = new BJObject();
                AddIfNotZero(effect, "radius", traits.Effect.RadiusCells);
                AddIfNotZero(effect, "unitDamage", traits.Effect.UnitDamage);
                AddIfNotZero(effect, "kills", traits.Effect.Kills);
                AddIfNotZero(effect, "buildingDamage", traits.Effect.BuildingDamage);
                AddIfNotZero(effect, "takes", traits.Effect.Takes);
                AddIfNotZero(effect, "minTargets", traits.Effect.MinTargets);
                AddIfNotZero(effect, "copies", traits.Effect.Copies);
                AddIfNotZero(effect, "hitBuildingDamage", traits.Effect.HitBuildingDamage);
                AddIfNotZero(effect, "coreRadius", traits.Effect.CoreRadiusCells);
                AddIfNotZero(effect, "coreBuildingDamage", traits.Effect.CoreBuildingDamage);
                dom.Add("effect", effect);
            }

            if (traits.TerrainUses != AiTerrainUses.None)
            {
                dom.Add("terrain", Names(BitNames(AiTerrainUseNames, (int)traits.TerrainUses)));
            }

            return dom;
        }

        private static void AddIfNotZero(BJObject dom, string key, int value)
        {
            if (value != 0)
            {
                dom.Add(key, value);
            }
        }

        private static int NameBit(string[] names, string name, string what)
        {
            int bit = Array.IndexOf(names, name);
            if (bit < 0)
            {
                throw new ArgumentException("unknown " + what + " \"" + name + "\"");
            }

            return 1 << bit;
        }

        private static string[] BitNames(string[] names, int flags)
        {
            int count = 0;
            for (int bit = 0; bit < names.Length; bit++)
            {
                if ((flags & (1 << bit)) != 0)
                {
                    count++;
                }
            }

            var result = new string[count];
            count = 0;
            for (int bit = 0; bit < names.Length; bit++)
            {
                if ((flags & (1 << bit)) != 0)
                {
                    result[count++] = names[bit];
                }
            }

            return result;
        }
    }
}
