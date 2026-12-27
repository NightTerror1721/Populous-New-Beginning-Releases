using System.Collections.Generic;

namespace Populous.Formats.Graphics
{
    /// <summary>
    /// The sprites of the original's effects bank <c>data/hfx0-0.dat</c> the game draws by itself, under our names (§8 bis.3):
    /// the importer writes each to a PNG of that name, and the views load them by name, never by the original's index.
    /// </summary>
    public static class HfxSprites
    {
        /// <summary>Frames of a chimney smoke strip.</summary>
        public const int SmokeFrames = 16;

        /// <summary>
        /// The smoke strips' pixels are not colours but the strength of the ghost blend, palette indices 33 (faint) … 47
        /// (dense) [P: the direction]: the importer writes them white with that strength as alpha.
        /// </summary>
        public const int SmokeRampFirst = 33;

        /// <summary>The last index of the smoke ramp.</summary>
        public const int SmokeRampLast = 47;

        /// <summary>
        /// How the 1.5 drew the vehicle icons of tribes 5-8 (<c>boat-4</c> …): those of tribes 1-4 in other colours, by seat − 4
        /// (palette index → index; measured). Used for a copy that lacks them.
        /// </summary>
        private static readonly (byte From, byte To)[][] SeatColours =
        {
            new (byte, byte)[] { (218, 144), (219, 144), (221, 145), (222, 146) },
            new (byte, byte)[] { (242, 210), (243, 211), (244, 211), (245, 212) },
            new (byte, byte)[] { (234, 185), (235, 185), (236, 186), (239, 187) },
            new (byte, byte)[] { (225, 134), (226, 135), (227, 135), (228, 137) },
        };

        private static readonly (byte From, byte To) BoatHull = (129, 181);

        /// <summary>What to draw for World View icon <paramref name="name"/> when the bank lacks it: another icon and its colour map.</summary>
        public static bool TryStandIn(string name, out int index, out byte[] colours)
        {
            index = -1;
            colours = null;
            int dash = name.LastIndexOf('-');
            string kind = dash > 0 ? name.Substring(0, dash) : string.Empty;
            int seat = name[name.Length - 1] - '4';
            if ((kind != "boat" && kind != "balloon") || dash != name.Length - 2 || (uint)seat >= (uint)SeatColours.Length)
            {
                return false;
            }

            index = WorldView[kind + "-" + (char)('0' + seat)];
            colours = new byte[256];
            for (int i = 0; i < colours.Length; i++)
            {
                colours[i] = (byte)i;
            }

            foreach ((byte from, byte to) in SeatColours[seat])
            {
                colours[from] = to;
            }

            if (kind == "boat")
            {
                colours[BoatHull.From] = BoatHull.To;
            }

            return true;
        }

        /// <summary>Info popup and command icons: our name → hfx0-0 index.</summary>
        public static readonly IReadOnlyDictionary<string, int> Info = new Dictionary<string, int>
        {
            ["log"] = 40,
            ["dismantle"] = 46,
            ["dismantle-blink"] = 47,
            ["house"] = 49,
            ["house-hover"] = 50,
            ["house-pressed"] = 51,
            ["stalk"] = 52,
            ["selected"] = 53,
            ["vehicle"] = 60,
            ["vehicle-pressed"] = 61,
            ["person-brave"] = 75,
            ["person-warrior"] = 76,
            ["person-preacher"] = 77,
            ["person-spy"] = 78,
            ["person-firewarrior"] = 79,
            ["person-shaman"] = 80,
            ["person-angel-of-death"] = 81,
            ["command-move"] = 25,
            ["command-attack"] = 26,
            ["command-enter"] = 27,
            ["command-gather-tree"] = 28,
            ["command-sabotage"] = 29,
            ["command-build"] = 30,
            ["command-vehicle"] = 31,
            ["command-boat"] = 32,
            ["command-dismantle"] = 33,
            ["command-pray"] = 34,
            ["command-disguise"] = 35,
            ["command-guard"] = 36,
            ["command-gather-pile"] = 37,
            ["command-discovery"] = 38,
            ["command-idle"] = 39,
        };

        /// <summary>
        /// World View icons: built buildings by model (huts by occupants, towers by occupant), vehicles by tribe, worship heads
        /// by kind, the fight's crossed swords.
        /// </summary>
        public static readonly IReadOnlyDictionary<string, int> WorldView = BuildWorldView();

        private static Dictionary<string, int> BuildWorldView()
        {
            var icons = new Dictionary<string, int>
            {
                ["tower"] = 0x78,
                ["tower-brave"] = 0xa3,
                ["tower-warrior"] = 0x74,
                ["tower-preacher"] = 0x76,
                ["tower-spy"] = 0x77,
                ["tower-firewarrior"] = 0x75,
                ["tower-shaman"] = 0x85,
                ["temple"] = 0xa6,
                ["spy-training"] = 0xa7,
                ["warrior-training"] = 0xa4,
                ["firewarrior-training"] = 0xa5,
                ["boathouse"] = 0xa8,
                ["balloon-hut"] = 0xa9,
                ["guard-post"] = 0x43b,
                ["vault-of-knowledge"] = 0x79,
                ["prison"] = 0x95,
                ["building"] = 0x434,
                ["totem-pole"] = 0x7a,
                ["obelisk"] = 0x7b,
                ["stone-head"] = 0x7c,
                ["fight"] = 59,
            };

            for (int i = 0; i < 4; i++)
            {
                icons["hut-" + i] = 0x86 + i;
                icons["boat-" + i] = 0x7d + i;
                icons["boat-" + (i + 4)] = 0x6bb + i;
                icons["balloon-" + i] = 0x81 + i;
                icons["balloon-" + (i + 4)] = 0x6bf + i;
            }

            for (int i = 0; i < 5; i++)
            {
                icons["hut-2-" + i] = 0x8a + i;
            }

            for (int i = 0; i < 6; i++)
            {
                icons["hut-3-" + i] = 0x8f + i;
            }

            return icons;
        }

        /// <summary>First hfx0-0 index of each chimney smoke strip (the original effect 7: subtype 74 full, 75 partly
        /// full).</summary>
        public static readonly IReadOnlyDictionary<string, int> Smoke = new Dictionary<string, int>
        {
            ["smoke-full"] = 1329,
            ["smoke-puff"] = 1385,
        };
    }
}
