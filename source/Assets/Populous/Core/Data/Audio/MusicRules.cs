using System.Collections.Generic;

namespace Populous.Data.Audio
{
    /// <summary>The music of <c>audio.json</c> (plan F14.8).</summary>
    public sealed class MusicRules
    {
        /// <summary>Clip folder of the original music.</summary>
        public const string OriginalFolder = "original/music/";

        /// <summary>The set used unless settings or the level pick another.</summary>
        public string Default = "original15";

        /// <summary>The sets.</summary>
        public List<MusicSet> Sets = new List<MusicSet>();

        /// <summary>The set named <paramref name="id"/>, else <see cref="Default"/>, else the first (null when none).</summary>
        public MusicSet Find(string id)
        {
            MusicSet fallback = null;
            for (int i = 0; i < Sets.Count; i++)
            {
                if (Sets[i].Id == id)
                {
                    return Sets[i];
                }

                if (Sets[i].Id == Default || fallback == null && i == 0)
                {
                    fallback = Sets[i];
                }
            }

            return fallback;
        }

        /// <summary>
        /// The original sets: <c>original15</c> (the 1.5's model, trios 1–6) and <c>originalTB</c> (the original's drums, banks
        /// 1–10; bank 2 has no alt loop).
        /// </summary>
        public static MusicRules Original()
        {
            string[] game = { Clip("1_idea13"), Clip("2_idea16"), Clip("3_idea17"), Clip("4_idea19") };
            var tracks = new MusicSet { Id = "original15", Model = MusicModel.Tracks15, FrontEnd = Clip("0_idea11") };
            tracks.Game.AddRange(game);
            for (int k = 1; k <= 6; k++)
            {
                tracks.Trios.Add(new MusicTrio { Start = Clip("1_" + k + "a"), Fight = Clip("2_" + k + "b") });
            }

            var drums = new MusicSet { Id = "originalTB", Model = MusicModel.Drums, FrontEnd = Clip("0_idea11") };
            drums.Game.AddRange(game);
            for (int k = 1; k <= 10; k++)
            {
                drums.Banks.Add(new MusicBank
                {
                    Calm = Clip("0_" + k + "a"),
                    Attack = Clip("1_" + k + "a"),
                    Fight = Clip("2_" + k + "b"),
                    FightAlt = k == 2 ? null : Clip("3_" + k + "c"),
                });
            }

            var rules = new MusicRules();
            rules.Sets.Add(tracks);
            rules.Sets.Add(drums);
            return rules;
        }

        private static string Clip(string name) => OriginalFolder + name;
    }
}
