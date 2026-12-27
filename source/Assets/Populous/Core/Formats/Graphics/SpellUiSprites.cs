using System.Collections.Generic;

namespace Populous.Formats.Graphics
{
    /// <summary>
    /// The original's sprites of the spell panel, the cast cursor and the range ring, under our names: the importer writes each
    /// one to a PNG of that name and the UI loads names, never the original's indices. Banks: <c>data/hfx0-0.dat</c> (panel,
    /// ring, no-sign) and <c>data/POINT0-0.DAT</c> (pointer, cursor icons, walk icon).
    /// </summary>
    public static class SpellUiSprites
    {
        /// <summary>The pointer bank.</summary>
        public const string PointerBank = "POINT0-0.DAT";

        /// <summary>The effects bank.</summary>
        public const string HfxBank = "HFX0-0.DAT";

        /// <summary>Frames of the spell pointer (POINT0-0 30 + game turn &amp; 3).</summary>
        public const int PointerFrames = 4;

        /// <summary>Frames of the walk icon.</summary>
        public const int WalkFrames = 4;

        /// <summary>Frames of the range ring's dot (hfx 1466 + (anim clock + i) % 12).</summary>
        public const int RingFrames = 12;

        /// <summary>Frames of the charge bar's sparkle (hfx 1300 + rnd(4)).</summary>
        public const int SparkleFrames = 4;

        /// <summary>Pieces of a button frame (8×8 each; a 9-slice).</summary>
        public const int FramePieces = 9;

        /// <summary>The centre piece of a 9-slice: its slot in our piece order (TL, top, TR, left, centre, right, BL, bottom, BR).</summary>
        public const int CentrePiece = 4;

        /// <summary>A missing piece of a hollow 9-slice.</summary>
        public const int NoPiece = -1;

        // Before the tables that use it (static initialisers run in order). Every frame table holds its nine sprites in this
        // order of first + k (u16 entries 0x18 bytes apart, read from the original).
        private static readonly int[] SliceOrder = { 0, 4, 1, 6, 8, 7, 2, 5, 3 };

        /// <summary>The panel icons of a spell: available, not available, clicked (hfx0-0, 28×25; Volcano 29×25).</summary>
        public static readonly IReadOnlyDictionary<string, (int Available, int Unavailable, int Clicked)> Icons =
            new Dictionary<string, (int, int, int)>
            {
                ["blast"] = (355, 373, 391),
                ["lightning"] = (356, 374, 392),
                ["whirlwind"] = (357, 375, 393),
                ["insect-plague"] = (358, 376, 394),
                ["invisibility"] = (359, 377, 395),
                ["hypnotism"] = (360, 378, 396),
                ["firestorm"] = (361, 379, 397),
                ["ghost-army"] = (362, 380, 398),
                ["erosion"] = (363, 381, 399),
                ["swamp"] = (364, 382, 400),
                ["land-bridge"] = (365, 383, 401),
                ["angel-of-death"] = (366, 384, 402),
                ["earthquake"] = (367, 385, 403),
                ["flatten"] = (368, 386, 404),
                ["volcano"] = (369, 387, 405),
                ["convert"] = (370, 388, 406),
                ["armageddon"] = (354, 372, 390),
                ["shield"] = (408, 409, 410),
                ["bloodlust"] = (411, 412, 413),
                ["teleport"] = (371, 389, 407),
            };

        /// <summary>
        /// The discovery picture of a spell (hfx0-0): drawn by the reward announcement into 32×32 and blown up 4×; greyer than
        /// the panel icon.
        /// </summary>
        public static readonly IReadOnlyDictionary<string, int> DiscoveryIcons = new Dictionary<string, int>
        {
            ["blast"] = 1058, ["lightning"] = 1059, ["whirlwind"] = 1060, ["insect-plague"] = 1061, ["invisibility"] = 1062,
            ["hypnotism"] = 1063, ["firestorm"] = 1064, ["ghost-army"] = 1065, ["erosion"] = 1066, ["swamp"] = 1067,
            ["land-bridge"] = 1068, ["angel-of-death"] = 1069, ["earthquake"] = 1070, ["flatten"] = 1071, ["volcano"] = 1072,
            ["convert"] = 1073, ["armageddon"] = 1056, ["shield"] = 414, ["bloodlust"] = 415, ["teleport"] = 1074,
        };

        /// <summary>The cast cursor's spell icon (POINT0-0; drawn top-left at mouse x, y − 16).</summary>
        public static readonly IReadOnlyDictionary<string, int> BuildingIcons = new Dictionary<string, int>
        {
            ["hut"] = 1028,
            ["tower"] = 1029,
            ["warrior-training"] = 1030,
            ["firewarrior-training"] = 1031,
            ["temple"] = 1032,
            ["spy-training"] = 1033,
            ["boathouse"] = 1034,
            ["balloon-hut"] = 1035,
            ["guard-post"] = 1036,
        };

        /// <summary>From a building icon to its off (plain) and held (white) sets.</summary>
        public const int BuildingIconSet = 9;

        public static readonly IReadOnlyDictionary<string, int> CursorIcons = new Dictionary<string, int>
        {
            ["blast"] = 41,
            ["lightning"] = 49,
            ["whirlwind"] = 44,
            ["insect-plague"] = 46,
            ["invisibility"] = 45,
            ["hypnotism"] = 47,
            ["firestorm"] = 54,
            ["ghost-army"] = 43,
            ["erosion"] = 50,
            ["swamp"] = 53,
            ["land-bridge"] = 48,
            ["angel-of-death"] = 55,
            ["earthquake"] = 52,
            ["flatten"] = 51,
            ["volcano"] = 56,
            ["convert"] = 42,
            ["armageddon"] = 40,
            ["shield"] = 39,
            ["bloodlust"] = 38,
            ["teleport"] = 57,
        };

        /// <summary>
        /// The 9-slice button frames, hfx0-0 pieces in stored order: normal, pressed and hover of an available spell, and of a
        /// not-yet-available (bonus-only) one.
        /// </summary>
        public static readonly IReadOnlyDictionary<string, int[]> Frames = new Dictionary<string, int[]>
        {
            ["frame-normal"] = Slices(821),
            ["frame-pressed"] = Slices(839),
            ["frame-hover"] = Slices(830),
            ["frame-unavailable"] = Slices(510),
            ["frame-unavailable-pressed"] = Slices(528),
            ["frame-unavailable-hover"] = Slices(519),
            // The building panel's own set; an off building button is the rest frame drawn translucent.
            ["building-frame-normal"] = Slices(794),
            ["building-frame-hover"] = Slices(803),
            ["building-frame-pressed"] = Slices(812),
        };

        /// <summary>
        /// 9-slices without a centre (4×4 pieces; the centre slot is <see cref="NoPiece"/>), in the same stored order: the
        /// charge bar's sunken well (1018 top, 1015 TR, 1020 left, 1021 right, 1016 BL, 1019 bottom, 1017 BR) and the tooltip
        /// box's frame.
        /// </summary>
        public static readonly IReadOnlyDictionary<string, int[]> HollowFrames = new Dictionary<string, int[]>
        {
            ["bar-well"] = Hollow(1014),
            ["tooltip-frame"] = Hollow(591),
        };

        /// <summary>
        /// Single hfx0-0 sprites: charge pips (4×6: blue charge, empty, red "once" charge, not available, not available
        /// pressed, empty pressed), the "?" of a discoverable spell, the cursor's no-sign (23×22) and the ring dot's shadow
        /// dash (9×2).
        /// </summary>
        public static readonly IReadOnlyDictionary<string, int> Fixed = new Dictionary<string, int>
        {
            ["pip-charge"] = 54,
            ["pip-empty"] = 55,
            ["pip-bonus"] = 65,
            ["pip-unavailable"] = 66,
            ["pip-unavailable-pressed"] = 67,
            ["pip-empty-pressed"] = 68,
            ["question"] = 1056,
            ["no-sign"] = 589,
            ["ring-shadow"] = 70,
            ["building-question"] = 1055, // Button state 4 (hfx 0x20f8 / 8)
        };

        /// <summary>
        /// Strips of hfx0-0 drawn tinted at variant 0: the ring dot (32×32; indices 0x21–0x2a → palette 129 (229,220,214) at
        /// alpha 17…170) and the charge bar's sparkle (100×100; 0x22–0x2f → the same colour at alpha 34…255). Alpha blended,
        /// not additive.
        /// </summary>
        public static readonly IReadOnlyDictionary<string, (int First, int Frames)> TintedStrips = new Dictionary<string, (int, int)>
        {
            ["ring-dot"] = (1466, RingFrames),
            ["charge-sparkle"] = (1300, SparkleFrames),
        };

        /// <summary>Strips of POINT0-0: the spell pointer (17×17, hotspot 0,0) and the walk icon (out of range: "she will walk").</summary>
        public static readonly IReadOnlyDictionary<string, (int First, int Frames)> PointerStrips = new Dictionary<string, (int, int)>
        {
            ["spell-pointer"] = (30, PointerFrames),
            ["walk"] = (80, WalkFrames),
        };

        /// <summary>
        /// Every sprite to import, in a fixed order: panel icons, button frames (pieces in the stored 9-slice order), single
        /// hollow frames (no centre), single sprites, tinted strips (hfx0-0); cursor icons and pointer strips (POINT0-0).
        /// </summary>
        /// <summary>The spell and building icons only (normal, unavailable, clicked): the HUD theme packs them into its atlas (F13 D20).</summary>
        public static IReadOnlyList<SpellUiSprite> IconSprites()
        {
            var all = new List<SpellUiSprite>();
            AddIcons(all);
            foreach (KeyValuePair<string, int> icon in DiscoveryIcons)
            {
                all.Add(new SpellUiSprite(IconName(icon.Key, "discovery"), false, icon.Value, false));
            }

            return all;
        }

        public static IReadOnlyList<SpellUiSprite> All()
        {
            var all = new List<SpellUiSprite>();
            AddIcons(all);
            foreach (KeyValuePair<string, int[]> frame in Frames)
            {
                for (int i = 0; i < frame.Value.Length; i++)
                {
                    all.Add(new SpellUiSprite(FrameName(frame.Key, i), false, frame.Value[i], false));
                }
            }

            foreach (KeyValuePair<string, int[]> frame in HollowFrames)
            {
                for (int i = 0; i < frame.Value.Length; i++)
                {
                    if (frame.Value[i] != NoPiece)
                    {
                        all.Add(new SpellUiSprite(FrameName(frame.Key, i), false, frame.Value[i], false));
                    }
                }
            }

            foreach (KeyValuePair<string, int> sprite in Fixed)
            {
                all.Add(new SpellUiSprite(sprite.Key, false, sprite.Value, false));
            }

            foreach (KeyValuePair<string, (int First, int Frames)> strip in TintedStrips)
            {
                for (int i = 0; i < strip.Value.Frames; i++)
                {
                    all.Add(new SpellUiSprite(FrameName(strip.Key, i), false, strip.Value.First + i, true));
                }
            }

            foreach (KeyValuePair<string, int> cursor in CursorIcons)
            {
                all.Add(new SpellUiSprite(CursorName(cursor.Key), true, cursor.Value, false));
            }

            foreach (KeyValuePair<string, (int First, int Frames)> strip in PointerStrips)
            {
                for (int i = 0; i < strip.Value.Frames; i++)
                {
                    all.Add(new SpellUiSprite(FrameName(strip.Key, i), true, strip.Value.First + i, false));
                }
            }

            return all;
        }

        /// <summary>The PNG name of a panel icon: <c>icon-{spell}-available</c>, <c>-unavailable</c>, <c>-clicked</c>.</summary>
        public static string IconName(string spell, string state) => "icon-" + spell + "-" + state;

        /// <summary>The PNG name of a building panel icon: <c>building-icon-{id}-available</c>, <c>-unavailable</c>, <c>-clicked</c>.</summary>
        public static string BuildingIconName(string id, string state) => "building-icon-" + id + "-" + state;

        /// <summary>The PNG name of a cursor icon: <c>cursor-{spell}</c>.</summary>
        public static string CursorName(string spell) => "cursor-" + spell;

        /// <summary>The PNG name of frame <paramref name="frame"/> of a strip, or piece of a 9-slice frame: <c>{id}-{frame:00}</c>.</summary>
        public static string FrameName(string id, int frame) => id + "-" + frame.ToString("00", System.Globalization.CultureInfo.InvariantCulture);

        private static int[] Slices(int first)
        {
            var run = new int[FramePieces];
            for (int i = 0; i < run.Length; i++)
            {
                run[i] = first + SliceOrder[i];
            }

            return run;
        }

        private static int[] Hollow(int first)
        {
            int[] run = Slices(first);
            run[CentrePiece] = NoPiece;
            return run;
        }
    
        private static void AddIcons(List<SpellUiSprite> all)
        {
            foreach (KeyValuePair<string, (int Available, int Unavailable, int Clicked)> icon in Icons)
            {
                all.Add(new SpellUiSprite(IconName(icon.Key, "available"), false, icon.Value.Available, false));
                all.Add(new SpellUiSprite(IconName(icon.Key, "unavailable"), false, icon.Value.Unavailable, false));
                all.Add(new SpellUiSprite(IconName(icon.Key, "clicked"), false, icon.Value.Clicked, false));
            }

            foreach (KeyValuePair<string, int> icon in BuildingIcons)
            {
                all.Add(new SpellUiSprite(BuildingIconName(icon.Key, "available"), false, icon.Value, false));
                all.Add(new SpellUiSprite(BuildingIconName(icon.Key, "unavailable"), false, icon.Value + BuildingIconSet, false));
                all.Add(new SpellUiSprite(BuildingIconName(icon.Key, "clicked"), false, icon.Value + (2 * BuildingIconSet), false));
            }
        }
    }
}
