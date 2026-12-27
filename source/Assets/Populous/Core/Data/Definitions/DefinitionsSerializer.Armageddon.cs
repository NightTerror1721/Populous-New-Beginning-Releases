using System.Collections.Generic;
using BinJson2;
using Populous.Data.Content;

namespace Populous.Data.Definitions
{
    /// <summary>The <c>armageddon</c> block (plan F11.5.2): numbers by key plus its lists; every key optional.</summary>
    public static partial class DefinitionsSerializer
    {
        private static readonly string[] ArmageddonListKeys = { "slotOrder", "keepScenery", "keepEffects", "rankOrder", "buildingPeople", "randomArmy", "duel", "arena", "burnEffect" };
        private static readonly string[] ArmageddonPeopleKeys = { "building", "unit", "count" };
        private static readonly string[] ArmageddonDuelKeys = { "shield", "shielded", "open" };
        private static readonly string[] ArmageddonArenaKeys = { "side", "heights", "apron" };

        private static ArmageddonRules ArmageddonFromDom(BJObject dom, ContentTrust trust)
        {
            ArmageddonRules original = ArmageddonRules.Original;
            if (dom == null)
            {
                return original;
            }

            string section = original.Section;
            var keys = new string[original.Keys.Count + ArmageddonListKeys.Length];
            for (int i = 0; i < original.Keys.Count; i++)
            {
                keys[i] = original.Keys[i];
            }

            for (int i = 0; i < ArmageddonListKeys.Length; i++)
            {
                keys[original.Keys.Count + i] = ArmageddonListKeys[i];
            }

            DomFields.CheckKeys(dom, section, trust, keys);
            int[] values = RuleValuesFromDom(dom, original);

            string[] rankOrder = ArmageddonIdsFromDom(dom, "rankOrder", section);
            string[] keepScenery = ArmageddonIdsFromDom(dom, "keepScenery", section);
            string[] keepEffects = ArmageddonIdsFromDom(dom, "keepEffects", section);

            int[] slotOrder = null;
            BJArray slots = DomFields.OptionalArray(dom, "slotOrder", section);
            if (slots != null)
            {
                slotOrder = new int[slots.Count];
                for (int i = 0; i < slotOrder.Length; i++)
                {
                    slotOrder[i] = DomFields.AsInt(slots[i], DomFields.Index(section + ".slotOrder", i));
                }
            }

            ArmageddonPeople[] buildingPeople = ArmageddonPeopleFromDom(dom, "buildingPeople", section, trust, true);
            ArmageddonPeople[] randomArmy = ArmageddonPeopleFromDom(dom, "randomArmy", section, trust, false);
            string shielded = null;
            string open = null;
            string shield = null;
            BJObject duel = DomFields.OptionalObject(dom, "duel", section);
            if (duel != null)
            {
                string duelPath = DomFields.Path(section, "duel");
                DomFields.CheckKeys(duel, duelPath, trust, ArmageddonDuelKeys);
                shielded = DomFields.OptionalString(duel, "shielded", duelPath, null);
                open = DomFields.OptionalString(duel, "open", duelPath, null);
                shield = DomFields.OptionalString(duel, "shield", duelPath, null);
            }

            int side = 0;
            short[] heights = null;
            int[] apron = null;
            BJObject arena = DomFields.OptionalObject(dom, "arena", section);
            if (arena != null)
            {
                string arenaPath = DomFields.Path(section, "arena");
                DomFields.CheckKeys(arena, arenaPath, trust, ArmageddonArenaKeys);
                side = DomFields.RequiredInt(arena, "side", arenaPath, 2, 128);
                BJArray rays = DomFields.OptionalArray(arena, "apron", arenaPath);
                if (rays != null)
                {
                    apron = new int[rays.Count];
                    for (int i = 0; i < apron.Length; i++)
                    {
                        apron[i] = DomFields.AsInt(rays[i], DomFields.Index(arenaPath + ".apron", i));
                    }
                }

                BJArray list = DomFields.RequiredArray(arena, "heights", arenaPath);
                heights = new short[list.Count];
                for (int i = 0; i < heights.Length; i++)
                {
                    int h = DomFields.AsInt(list[i], DomFields.Index(arenaPath + ".heights", i));
                    if (h < 0 || h > short.MaxValue)
                    {
                        throw new ContentFormatException(DomFields.Index(arenaPath + ".heights", i), "a height in 0 … " + short.MaxValue + " expected");
                    }

                    heights[i] = (short)h;
                }
            }

            return Wrap(section, () => new ArmageddonRules(values, rankOrder, buildingPeople, randomArmy, shielded, open, side, heights, slotOrder, keepScenery, keepEffects, apron, DomFields.OptionalString(dom, "burnEffect", section, null), shield));
        }

        private static string[] ArmageddonIdsFromDom(BJObject dom, string key, string section)
        {
            BJArray list = DomFields.OptionalArray(dom, key, section);
            if (list == null)
            {
                return null;
            }

            var ids = new string[list.Count];
            for (int i = 0; i < ids.Length; i++)
            {
                ids[i] = DomFields.AsString(list[i], DomFields.Index(section + "." + key, i));
            }

            return ids;
        }

        private static BJArray ArmageddonIdsToDom(IReadOnlyList<string> ids)
        {
            var list = new BJArray(ids.Count);
            foreach (string id in ids)
            {
                list.Add(id);
            }

            return list;
        }

        private static ArmageddonPeople[] ArmageddonPeopleFromDom(BJObject dom, string key, string section, ContentTrust trust, bool building)
        {
            BJArray list = DomFields.OptionalArray(dom, key, section);
            if (list == null)
            {
                return null;
            }

            var read = new ArmageddonPeople[list.Count];
            for (int i = 0; i < read.Length; i++)
            {
                string path = DomFields.Index(section + "." + key, i);
                BJObject item = DomFields.AsObject(list[i], path);
                DomFields.CheckKeys(item, path, trust, ArmageddonPeopleKeys);
                string buildingId = building ? DomFields.RequiredString(item, "building", path) : null;
                string unit = DomFields.RequiredString(item, "unit", path);
                int count = DomFields.RequiredInt(item, "count", path, 0, 1000);
                read[i] = Wrap(path, () => new ArmageddonPeople(buildingId, unit, count));
            }

            return read;
        }

        private static BJObject ArmageddonToDom(ArmageddonRules rules)
        {
            BJObject dom = RuleSetToDom(rules);
            var slots = new BJArray(rules.SlotOrder.Count);
            foreach (int order in rules.SlotOrder)
            {
                slots.Add(order);
            }

            dom.Add("slotOrder", BJValue.FromArray(slots));
            dom.Add("keepScenery", BJValue.FromArray(ArmageddonIdsToDom(rules.KeepScenery)));
            dom.Add("keepEffects", BJValue.FromArray(ArmageddonIdsToDom(rules.KeepEffects)));
            dom.Add("burnEffect", rules.BurnEffect);
            dom.Add("rankOrder", BJValue.FromArray(ArmageddonIdsToDom(rules.RankOrder)));
            dom.Add("buildingPeople", BJValue.FromArray(ArmageddonPeopleToDom(rules.BuildingPeople, true)));
            dom.Add("randomArmy", BJValue.FromArray(ArmageddonPeopleToDom(rules.RandomArmy, false)));
            var duel = new BJObject();
            duel.Add("shield", rules.ShieldStatus);
            duel.Add("shielded", rules.ShieldedSpell);
            duel.Add("open", rules.OpenSpell);
            dom.Add("duel", BJValue.FromObject(duel));
            var arena = new BJObject();
            arena.Add("side", rules.ArenaSide);
            var apron = new BJArray(rules.Apron.Count);
            foreach (int d in rules.Apron)
            {
                apron.Add(d);
            }

            arena.Add("apron", BJValue.FromArray(apron));
            var heights = new BJArray(rules.Arena.Count);
            foreach (short h in rules.Arena)
            {
                heights.Add(h);
            }

            arena.Add("heights", BJValue.FromArray(heights));
            dom.Add("arena", BJValue.FromObject(arena));
            return dom;
        }

        private static BJArray ArmageddonPeopleToDom(IReadOnlyList<ArmageddonPeople> people, bool building)
        {
            var list = new BJArray(people.Count);
            foreach (ArmageddonPeople p in people)
            {
                var item = new BJObject();
                if (building)
                {
                    item.Add("building", p.Building);
                }

                item.Add("unit", p.Unit);
                item.Add("count", p.Count);
                list.Add(BJValue.FromObject(item));
            }

            return list;
        }
    }
}
