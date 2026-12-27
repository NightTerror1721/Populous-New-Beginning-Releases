using System;
using System.Collections.Generic;
using BinJson2;
using Populous.Data.Content;

namespace Populous.Data.Audio
{
    /// <summary>The <c>music</c> section of <c>audio.json</c> (plan F14.8), read and written by <see cref="AudioRulesSerializer"/>.</summary>
    internal static class MusicRulesDom
    {
        private const string Root = "music";

        private static readonly string[] MusicKeys = { "default", "sets" };

        private static readonly string[] SetKeys =
        {
            "id", "model", "frontEnd", "game", "trios", "banks", "startDelayMs", "fightDelayMs", "droneMaxMs", "fightAltEvery", "fightVolumePercent",
        };

        private static readonly string[] TrioKeys = { "start", "fight" };

        private static readonly string[] BankKeys = { "calm", "attack", "fight", "fightAlt" };

        public static BJObject ToDom(MusicRules m)
        {
            var dom = new BJObject();
            dom.Add("default", m.Default ?? string.Empty);
            var sets = new BJArray(m.Sets.Count);
            foreach (MusicSet s in m.Sets)
            {
                var o = new BJObject();
                o.Add("id", s.Id);
                o.Add("model", ModelName(s.Model));
                Add(o, "frontEnd", s.FrontEnd);
                var game = new BJArray(s.Game.Count);
                foreach (string clip in s.Game)
                {
                    game.Add(clip);
                }

                o.Add("game", game);
                var trios = new BJArray(s.Trios.Count);
                foreach (MusicTrio t in s.Trios)
                {
                    var to = new BJObject();
                    Add(to, "start", t.Start);
                    Add(to, "fight", t.Fight);
                    trios.Add(to);
                }

                o.Add("trios", trios);
                var banks = new BJArray(s.Banks.Count);
                foreach (MusicBank b in s.Banks)
                {
                    var bo = new BJObject();
                    Add(bo, "calm", b.Calm);
                    Add(bo, "attack", b.Attack);
                    Add(bo, "fight", b.Fight);
                    Add(bo, "fightAlt", b.FightAlt);
                    banks.Add(bo);
                }

                o.Add("banks", banks);
                o.Add("startDelayMs", s.StartDelayMs);
                o.Add("fightDelayMs", s.FightDelayMs);
                o.Add("droneMaxMs", s.DroneMaxMs);
                o.Add("fightAltEvery", s.FightAltEvery);
                o.Add("fightVolumePercent", s.FightVolumePercent);
                sets.Add(o);
            }

            dom.Add("sets", sets);
            return dom;
        }

        public static MusicRules FromDom(BJObject dom, ContentTrust trust)
        {
            DomFields.CheckKeys(dom, Root, trust, MusicKeys);
            var m = new MusicRules { Default = DomFields.OptionalString(dom, "default", Root, string.Empty) };
            BJArray sets = DomFields.OptionalArray(dom, "sets", Root);
            var ids = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; sets != null && i < sets.Count; i++)
            {
                string p = DomFields.Index(DomFields.Path(Root, "sets"), i);
                BJObject o = DomFields.AsObject(sets[i], p);
                DomFields.CheckKeys(o, p, trust, SetKeys);
                var s = new MusicSet
                {
                    Id = DomFields.RequiredString(o, "id", p),
                    Model = ParseModel(DomFields.RequiredString(o, "model", p), DomFields.Path(p, "model")),
                    FrontEnd = DomFields.OptionalString(o, "frontEnd", p, null),
                };
                if (!ids.Add(s.Id))
                {
                    throw new ContentFormatException(DomFields.Path(p, "id"), "\"" + s.Id + "\" twice");
                }

                BJArray game = DomFields.OptionalArray(o, "game", p);
                for (int g = 0; game != null && g < game.Count; g++)
                {
                    s.Game.Add(DomFields.AsString(game[g], DomFields.Index(DomFields.Path(p, "game"), g)));
                }

                BJArray trios = DomFields.OptionalArray(o, "trios", p);
                for (int t = 0; trios != null && t < trios.Count; t++)
                {
                    string tp = DomFields.Index(DomFields.Path(p, "trios"), t);
                    BJObject to = DomFields.AsObject(trios[t], tp);
                    DomFields.CheckKeys(to, tp, trust, TrioKeys);
                    s.Trios.Add(new MusicTrio
                    {
                        Start = DomFields.RequiredString(to, "start", tp),
                        Fight = DomFields.RequiredString(to, "fight", tp),
                    });
                }

                BJArray banks = DomFields.OptionalArray(o, "banks", p);
                for (int b = 0; banks != null && b < banks.Count; b++)
                {
                    string bp = DomFields.Index(DomFields.Path(p, "banks"), b);
                    BJObject bo = DomFields.AsObject(banks[b], bp);
                    DomFields.CheckKeys(bo, bp, trust, BankKeys);
                    s.Banks.Add(new MusicBank
                    {
                        Calm = DomFields.RequiredString(bo, "calm", bp),
                        Attack = DomFields.RequiredString(bo, "attack", bp),
                        Fight = DomFields.RequiredString(bo, "fight", bp),
                        FightAlt = DomFields.OptionalString(bo, "fightAlt", bp, null),
                    });
                }

                s.StartDelayMs = DomFields.OptionalInt(o, "startDelayMs", p, s.StartDelayMs, 0, 60_000);
                s.FightDelayMs = DomFields.OptionalInt(o, "fightDelayMs", p, s.FightDelayMs, 0, 60_000);
                s.DroneMaxMs = DomFields.OptionalInt(o, "droneMaxMs", p, s.DroneMaxMs, 0, 600_000);
                s.FightAltEvery = DomFields.OptionalInt(o, "fightAltEvery", p, s.FightAltEvery, 1, 1000);
                s.FightVolumePercent = DomFields.OptionalInt(o, "fightVolumePercent", p, s.FightVolumePercent, 0, 100);
                if (s.Game.Count == 0 && s.FrontEnd == null)
                {
                    throw new ContentFormatException(p, "a music set needs game tracks or a front-end track");
                }

                if (s.Model == MusicModel.Drums && s.Banks.Count == 0)
                {
                    throw new ContentFormatException(DomFields.Path(p, "banks"), "the drums model needs a bank");
                }

                m.Sets.Add(s);
            }

            if (m.Default.Length > 0 && ids.Count > 0 && !ids.Contains(m.Default))
            {
                throw new ContentFormatException(DomFields.Path(Root, "default"), "unknown set \"" + m.Default + "\"");
            }

            return m;
        }

        private static string ModelName(MusicModel model) => model == MusicModel.Drums ? "drums" : "tracks15";

        private static MusicModel ParseModel(string name, string path) => name switch
        {
            "tracks15" => MusicModel.Tracks15,
            "drums" => MusicModel.Drums,
            _ => throw new ContentFormatException(path, "unknown music model \"" + name + "\" (tracks15, drums)"),
        };

        private static void Add(BJObject dom, string key, string value)
        {
            if (value != null)
            {
                dom.Add(key, value);
            }
        }
    }
}
