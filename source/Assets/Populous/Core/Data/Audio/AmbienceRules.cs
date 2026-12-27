using System.Collections.Generic;

namespace Populous.Data.Audio
{
    /// <summary>The ambience numbers of <c>audio.json</c> <c>ambience</c>.</summary>
    public sealed class AmbienceRules
    {
        /// <summary>Weights and loops are worked out this often, per second (the original: every drawn frame).</summary>
        public int UpdateHz = 10;

        /// <summary>
        /// The near half of the view, cells: from the camera focus <see cref="Behind"/> cells towards the camera and
        /// <see cref="HalfWidth"/> to each side (the original counts the drawn cells nearer than the middle depth; our
        /// rectangle stands in for it, [P]).
        /// </summary>
        public int Behind = 12;

        /// <summary>Half the width of the counted area, cells.</summary>
        public int HalfWidth = 12;

        /// <summary>Land above this height is high land (the original: cell height &gt; 0x200).</summary>
        public int HighLand = 512;

        /// <summary>Loop volume smoothing of the modern profile, ms (classic: none).</summary>
        public int SmoothMs = 500;

        /// <summary>Loops that sound at once (the original: the top 3 weights).</summary>
        public int TopLoops = 3;

        /// <summary>The spot chances are "one in N" per original frame at this rate (Q9: rates per second at 30 fps).</summary>
        public int FrameHz = 30;

        /// <summary>Birds: one in this many frames while trees are near (the original 128).</summary>
        public int BirdsOneIn = 128;

        /// <summary>Seagulls: one in this many frames while the near view is all sea (the original 256).</summary>
        public int SeagullsOneIn = 256;

        /// <summary>World View spot: one in this many frames (the original 128).</summary>
        public int SpaceOneIn = 128;

        /// <summary>The loop while a shielded thing is audible (0xc3), or null.</summary>
        public string Shield = "original/shield";

        /// <summary>The status that makes a unit shielded.</summary>
        public string ShieldStatus = "shield";

        /// <summary>The battle roar, or null.</summary>
        public string War = "original/war-loop";

        /// <summary>Fights before the roar: the <see cref="WarFrom"/>th and later each add (the original 7).</summary>
        public int WarFrom = 7;

        /// <summary>Each fight from <see cref="WarFrom"/> adds gain · 127 / this (the original 4).</summary>
        public int WarShare = 4;

        /// <summary>The profile of a world with no entry in <see cref="Worlds"/>.</summary>
        public string DefaultProfile = "default";

        /// <summary>The profiles.</summary>
        public List<AmbienceProfile> Profiles = new List<AmbienceProfile>();

        /// <summary>World id → profile id (the original by landscape number: 16 ice, 22 night birds, 30 hell).</summary>
        public Dictionary<string, string> Worlds = new Dictionary<string, string>(System.StringComparer.Ordinal);

        /// <summary>The profile of <paramref name="worldId"/> (its entry, else the default, else the first, else null).</summary>
        public AmbienceProfile ProfileFor(string worldId)
        {
            string id = worldId != null && Worlds.TryGetValue(worldId, out string named) ? named : DefaultProfile;
            AmbienceProfile first = null;
            foreach (AmbienceProfile p in Profiles)
            {
                if (p.Id == id)
                {
                    return p;
                }

                first ??= p;
            }

            foreach (AmbienceProfile p in Profiles)
            {
                if (p.Id == DefaultProfile)
                {
                    return p;
                }
            }

            return first;
        }

        /// <summary>The original game's ambience.</summary>
        public static AmbienceRules Original()
        {
            var rules = new AmbienceRules();
            rules.Profiles.Add(Profile("default", "original/sea-amb-loop", "original/spot-ambient", "original/seagull-ambient"));
            rules.Profiles.Add(Profile("ice", "original/icesea-amb-loop", "original/spot-ambient", "original/seagull-ambient"));
            rules.Profiles.Add(Profile("night", "original/sea-amb-loop", "original/spot-ambient2", "original/seagull-ambient"));
            AmbienceProfile hell = Profile("hell", "original/hellsea-amb-loop", "original/spot-ambient3", null);
            hell.Land = "original/hellland-amb-loop";
            hell.Coast = "original/hellcoast-amb-loop";
            hell.HighLand = "original/hellhigh-land-amb-loop";
            rules.Profiles.Add(hell);
            rules.Worlds.Add("original/rose-quartz", "ice");
            rules.Worlds.Add("original/starry-night", "night");
            rules.Worlds.Add("original/inferno", "hell");
            return rules;
        }

        private static AmbienceProfile Profile(string id, string sea, string birds, string seagulls) => new AmbienceProfile
        {
            Id = id,
            Land = "original/land-amb-loop",
            Coast = "original/coast-amb-loop",
            HighLand = "original/high-land-amb-loop",
            Sea = sea,
            Space = "original/space-amb-loop",
            Birds = birds,
            Seagulls = seagulls,
            SpaceSpot = "original/space-amb",
        };
    }
}
