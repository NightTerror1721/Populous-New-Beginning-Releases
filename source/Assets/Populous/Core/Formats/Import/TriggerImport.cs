using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Levels;
using Populous.Data.Pieces;
using Populous.Formats.Levels;

namespace Populous.Formats.Import
{
    /// <summary>
    /// The original's triggers and discoveries as pieces: each trigger kind becomes conditions and gates, its links become
    /// <c>spawn-linked</c> and <c>activate-trigger</c>, and the discoveries it links become the rewards of a
    /// <c>give-rewards</c> action. The original's overloaded fields get their real meaning: P (record +11) = people for the
    /// full worship rate, turns or tribe; W (+33) = worship needed; +37 = growth.
    /// </summary>
    public static class TriggerImport
    {
        /// <summary>The original's <c>TRIGGER_REACTIVATE_TIME</c>, the growth when the record gives none.</summary>
        public const int DefaultGrowth = 768;

        /// <summary>Turns between an obelisk's shaman presence and its fire.</summary>
        public const int ObeliskDelayTurns = 51;

        /// <summary>Scenery ids of the worship sites' other looks (object records 149, 8, 157, 147, 146).</summary>
        public static readonly string[] SiteLooks = { TotemLook, ObeliskLook, StatueLook, PermanentHeadLook, "stone-head-146" };

        /// <summary>The stone head of a trigger that gives a once reward (object 45).</summary>
        public const string OnceHeadLook = "stone-head";

        /// <summary>The stone head of a trigger that gives a permanent reward (object 147; 146 while worshipped).</summary>
        public const string PermanentHeadLook = "stone-head-147";

        /// <summary>The totem of any other trigger (object 149).</summary>
        public const string TotemLook = "totem-pole";

        /// <summary>The look of a shaman-presence trigger's site (object 8).</summary>
        public const string ObeliskLook = "obelisk";

        /// <summary>Building id of the vault of knowledge (the library a permanent obelisk becomes).</summary>
        public const string VaultBuilding = "vault-of-knowledge";

        /// <summary>The library trigger kind (the shaman worships inside the vault).</summary>
        public const byte LibraryKind = 4;

        /// <summary>Discovery availability of a once reward.</summary>
        public const byte OnceAvailability = 3;

        /// <summary>Discovery availability of a permanent reward.</summary>
        public const byte PermanentAvailability = 1;

        /// <summary>
        /// The look of the stone head on a trigger's cell, in the original's order: shaman presence → obelisk, the angel's
        /// trigger → gargoyle, a linked once reward → stone head, a linked permanent reward → permanent head, anything else →
        /// totem. Chosen once at import (plan F12.5, D2).
        /// </summary>
        public static string SiteLook(byte kind, bool givesOnce, bool givesPermanent) =>
            kind == 3 ? ObeliskLook : kind == 5 ? StatueLook : givesOnce ? OnceHeadLook : givesPermanent ? PermanentHeadLook : TotemLook;

        /// <summary>
        /// True when a trigger becomes a library at load: a shaman-presence trigger that links a permanent reward; its head is
        /// replaced by a vault of knowledge.
        /// </summary>
        public static bool BecomesLibrary(byte kind, bool givesPermanent) => kind == 3 && givesPermanent;

        /// <summary>The look of the statue that wakes an angel (head type 5).</summary>
        public const string StatueLook = "gargoyle";

        /// <summary>The original's mana transfer delay in a single-player game.</summary>
        public const int ManaDelayTurns = 1000;

        /// <summary>The reward piece of a discovery record, or null (logged) when it cannot be mapped.</summary>
        public static PieceUse Reward(in OriginalObject record, ImportReport report)
        {
            var data = new OriginalDiscovery(record);
            if (data.TriggerMode != 1)
            {
                report.Warn(record + ": discovery to walk to (mode " + data.TriggerMode + "): imported as a reward of its trigger like the others");
            }

            switch (data.RewardType)
            {
                case OriginalObjectType.Spell:
                case OriginalObjectType.Building:
                    bool spell = data.RewardType == OriginalObjectType.Spell;
                    string id = spell ? OriginalModels.SpellId(data.RewardModel) : OriginalModels.BuildingId(data.RewardModel);
                    if (id == null)
                    {
                        report.AddUnmapped(record, "discovery gives " + data.RewardType + " model " + data.RewardModel + ", which has no id");
                        return null;
                    }

                    string key = spell ? "spell" : "building";
                    switch (data.Availability)
                    {
                        case 1:
                        case 2:
                            return new PieceUse(spell ? "spell-permanent" : "building-permanent",
                                PieceArgs.ObjectOf((key, PieceArgs.Of(id)), ("scope", PieceArgs.Of(data.Availability == 1 ? "campaign" : "level"))));
                        case 3:
                            return new PieceUse(spell ? "spell-charges" : "building-uses",
                                PieceArgs.ObjectOf((key, PieceArgs.Of(id)), (spell ? "charges" : "uses", PieceArgs.Of(1))));
                        default:
                            report.AddUnmapped(record, "discovery availability " + data.Availability + " is unknown");
                            return null;
                    }

                case OriginalObjectType.General:
                    long mana = Math.Min(int.MaxValue, data.Mana);
                    return new PieceUse("mana", PieceArgs.ObjectOf(("amount", PieceArgs.Of(mana)), ("delayTurns", PieceArgs.Of(ManaDelayTurns))));
                default:
                    report.AddUnmapped(record, "discovery reward type " + (int)data.RewardType + " is unknown");
                    return null;
            }
        }

        /// <summary>
        /// A trigger record as a level trigger. <paramref name="elementOfRecord"/> maps linked record numbers to level
        /// elements, <paramref name="rewardOfRecord"/> linked discovery records to their reward pieces. <paramref name="site"/>
        /// is the placement of its worship site (or −1), <paramref name="library"/> true when it became a library at load
        /// (<see cref="BecomesLibrary"/>) and <paramref name="shamanOnly"/> true when only shamans may worship its site
        /// (Krampus). Uses 255 fire once and leave it dormant until a link wakes it.
        /// </summary>
        public static LevelTrigger ToTrigger(in OriginalObject record, TribeId owner, Dictionary<int, LevelElementRef> elementOfRecord,
            Dictionary<int, PieceUse> rewardOfRecord, ImportReport report, int site = -1, bool library = false, bool shamanOnly = false)
        {
            var data = new OriginalTrigger(record);
            int p = data.Unknown11;
            int w = Math.Max(0, (int)data.PrayTime);
            int growth = (data.ReactivationTime > 0 ? data.ReactivationTime : DefaultGrowth) / 4;
            bool dormant = data.Occurrences == 255;
            int uses = dormant ? 0 : data.Occurrences;
            byte kind = library ? LibraryKind : data.Kind;
            int delay = 0;
            var conditions = new List<PieceUse>(1);
            switch (kind)
            {
                case 1:
                    conditions.Add(Use("timer", ("turns", PieceArgs.Of(p))));
                    break;
                case 2:
                    conditions.Add(Use("tribe-defeated", ("tribe", PieceArgs.Of(p + 1))));
                    break;
                case 3:
                    // Shaman presence counts as presence 0 with shamans only: with a pray time it is worship.
                    conditions.Add(w == 0
                        ? Use("presence", ("who", PieceArgs.Of("shaman")))
                        : Use("worship", ("who", PieceArgs.Of("shaman")), ("peopleForFullRate", PieceArgs.Of(Math.Max(1, p))), ("needed", PieceArgs.Of(w))));
                    delay = ObeliskDelayTurns;
                    break;
                case 4:
                    conditions.Add(Use("worship", ("who", PieceArgs.Of("shaman")), ("inside", PieceArgs.Of(true)), ("peopleForFullRate", PieceArgs.Of(1)),
                        ("needed", PieceArgs.Of(Math.Max(1, w)))));
                    break;
                case 5:
                    // What it gives (the angel of death) are its links.
                    conditions.Add(w == 0
                        ? Use("presence", ("who", PieceArgs.Of("shaman")))
                        : Use("worship", ("who", PieceArgs.Of("shaman")), ("peopleForFullRate", PieceArgs.Of(Math.Max(1, p))), ("needed", PieceArgs.Of(w))));
                    break;
                default:
                    if (kind != 0)
                    {
                        report.Warn(record + ": trigger type " + kind + " is unknown; imported as presence");
                    }

                    conditions.Add(w == 0
                        ? Use("presence", ("who", PieceArgs.Of("person")))
                        : Use("worship", ("who", PieceArgs.Of(shamanOnly ? "shaman" : "person")), ("peopleForFullRate", PieceArgs.Of(Math.Max(1, p))), ("needed", PieceArgs.Of(w))));
                    break;
            }

            var links = new List<LevelElementRef>(OriginalTrigger.LinkCount);
            var rewards = new List<PieceArgs>();
            bool spawns = false;
            bool activates = false;
            for (int i = 0; i < OriginalTrigger.LinkCount; i++)
            {
                ushort number = data.Link(i);
                if (number == 0)
                {
                    continue;
                }

                if (rewardOfRecord.TryGetValue(number, out PieceUse reward))
                {
                    rewards.Add(PieceArgs.ObjectOf(("piece", PieceArgs.Of(reward.Piece)), ("args", reward.Args)));
                }
                else if (elementOfRecord.TryGetValue(number, out LevelElementRef element))
                {
                    links.Add(element);
                    spawns |= element.Kind == LevelElementKind.Placement;
                    activates |= element.Kind == LevelElementKind.Trigger;
                }
                else
                {
                    report.Warn(record + ": link to record " + number + ", which was not imported; dropped");
                }
            }

            var actions = new List<PieceUse>(3);
            if (spawns)
            {
                actions.Add(new PieceUse("spawn-linked"));
            }

            if (activates)
            {
                actions.Add(new PieceUse("activate-trigger"));
            }

            if (rewards.Count > 0)
            {
                actions.Add(Use("give-rewards", ("rewards", PieceArgs.ListOf(rewards))));
            }

            if (data.RandomValue != 0)
            {
                report.Warn(record + ": trigger chance 1 in " + data.RandomValue + " imported as a gate");
            }

            bool worships = conditions[0].Piece == "worship";
            var gates = new TriggerGates(uses, data.RandomValue, 1, worships ? growth : 0, delay, !data.StartInactive, dormant);
            return new LevelTrigger(WorldCoord.FromUnits(record.X, record.Z), owner, data.CellRadius, ConditionMode.All, conditions, gates, actions,
                links, data.CreatePlayerOwned ? LinkOwner.FiringTribe : LinkOwner.Template, default, site);
        }

        private static PieceUse Use(string piece, params (string, PieceArgs)[] args) => new PieceUse(piece, PieceArgs.ObjectOf(args));
    }
}
