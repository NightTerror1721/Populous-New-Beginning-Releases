using System;

namespace Populous.Formats.Animations
{
    /// <summary>
    /// The original's 168 animation entries (Script4 <c>S_ANIM_*</c>) and the draw-table rows 13 … 23 they use (§4.3),
    /// translated into our looks and clips. This is the anti-corruption table of people: the Script4 names stay here and
    /// nowhere else.
    /// </summary>
    public static class OriginalPersonAnimations
    {
        /// <summary>Entries in the table.</summary>
        public const int EntryCount = 168;

        /// <summary>Animations of the original's own tables (<c>VSTART-0.ANI</c>); the 1.5 appends 12 more, animals, which no entry uses.</summary>
        public const int OriginalAnimationCount = 99;

        /// <summary>First draw-table row used by people.</summary>
        public const int FirstRow = 13;

        /// <summary>Last draw-table row used by people.</summary>
        public const int LastRow = 23;

        /// <summary>Tribe layers of the original (4 tribes); our tribes 5-8 reuse them from the second bank.</summary>
        public const int TribeLayers = 4;

        /// <summary>Look of the entries of animals (bear, buffalo…): they have no drawings of their own in these tables.</summary>
        public const string CreatureLook = "creature";

        /// <summary>The shaman's look: one drawing per tribe in the original (8 designs with the 1.5's).</summary>
        public const string ShamanLook = "shaman";

        /// <summary>Look given to animations no entry uses.</summary>
        public const string UnclassifiedLook = "unclassified";

        // Animation (draw number / 8) of each entry, from the original.
        private static readonly byte[] Animations =
        {
            1, 0, 2, 4, 3, 0, 0, 0, 0, 0, 0, 0,
            0, 0, 0, 6, 6, 6, 6, 6, 53, 5, 5, 5,
            5, 5, 77, 11, 11, 11, 11, 11, 8, 8, 8, 8,
            8, 93, 12, 12, 12, 12, 12, 10, 10, 10, 10, 10,
            9, 9, 9, 9, 9, 13, 13, 13, 13, 13, 14, 14,
            14, 14, 14, 15, 15, 15, 15, 15, 16, 16, 16, 16,
            16, 18, 18, 18, 18, 18, 19, 19, 19, 19, 19, 25,
            25, 25, 25, 25, 39, 39, 39, 39, 39, 65, 7, 20,
            24, 21, 22, 23, 17, 17, 0, 0, 0, 0, 57, 61,
            31, 65, 37, 37, 37, 37, 37, 38, 38, 38, 38, 38,
            40, 40, 40, 40, 40, 69, 85, 44, 45, 73, 31, 48,
            48, 48, 48, 48, 49, 49, 49, 49, 49, 50, 50, 50,
            50, 50, 51, 51, 51, 51, 51, 0, 0, 0, 0, 0,
            52, 52, 52, 52, 52, 89, 91, 90, 92, 81, 97, 98,
        };

        // Draw-table row of each entry, from the original.
        private static readonly byte[] Rows =
        {
            13, 13, 13, 13, 13, 13, 13, 13, 13, 13, 13, 13,
            13, 13, 13, 14, 15, 16, 17, 18, 14, 14, 15, 16,
            17, 18, 13, 14, 15, 16, 17, 18, 14, 15, 16, 17,
            18, 14, 14, 15, 16, 17, 18, 14, 15, 16, 17, 18,
            14, 15, 16, 17, 18, 14, 15, 16, 17, 18, 14, 15,
            16, 17, 18, 14, 15, 16, 17, 18, 14, 15, 16, 17,
            18, 14, 15, 16, 17, 18, 14, 15, 16, 17, 18, 14,
            15, 16, 17, 18, 14, 15, 16, 17, 18, 14, 13, 19,
            19, 14, 14, 14, 19, 22, 14, 14, 14, 14, 14, 14,
            13, 14, 14, 15, 16, 17, 18, 14, 15, 16, 17, 18,
            14, 15, 16, 17, 18, 14, 14, 14, 14, 14, 13, 14,
            15, 16, 17, 18, 14, 15, 16, 17, 18, 14, 15, 16,
            17, 18, 14, 15, 16, 17, 18, 14, 14, 14, 14, 14,
            14, 15, 16, 17, 18, 14, 15, 18, 17, 14, 14, 14,
        };

        // Script4 names, without the S_ANIM_ prefix.
        private static readonly string[] Names =
        {
            "WILD_STAND",
            "WILD_RUN",
            "WILD_EAT",
            "WILD_DRINK",
            "WILD_KNEEL",
            "BEAR_STAND",
            "BEAR_RUN",
            "BUFFALO_STAND",
            "BUFFALO_RUN",
            "WOLF_STAND",
            "WOLF_RUN",
            "RABBIT_STAND",
            "RABBIT_RUN",
            "BEAVER_STAND",
            "BEAVER_RUN",
            "BRAVE_STAND",
            "WARRIOR_STAND",
            "RELIGIOUS_STAND",
            "SPY_STAND",
            "SUPER_STAND",
            "SHAMEN_STAND",
            "BRAVE_RUN",
            "WARRIOR_RUN",
            "RELIGIOUS_RUN",
            "SPY_RUN",
            "SUPER_RUN",
            "SHAMEN_RUN",
            "BRAVE_WORK",
            "WARRIOR_WORK",
            "RELIGIOUS_WORK",
            "SPY_WORK",
            "SUPER_WORK",
            "BRAVE_PRAY",
            "WARRIOR_PRAY",
            "RELIGIOUS_PRAY",
            "SPY_PRAY",
            "SUPER_PRAY",
            "SHAMEN_PRAY",
            "BRAVE_JUMP",
            "WARRIOR_JUMP",
            "RELIGIOUS_JUMP",
            "SPY_JUMP",
            "SUPER_JUMP",
            "BRAVE_STAND_WOOD",
            "WARRIOR_STAND_WOOD",
            "RELIGIOUS_STAND_WOOD",
            "SPY_STAND_WOOD",
            "SUPER_STAND_WOOD",
            "BRAVE_RUN_WOOD",
            "WARRIOR_RUN_WOOD",
            "RELIGIOUS_RUN_WOOD",
            "SPY_RUN_WOOD",
            "SUPER_RUN_WOOD",
            "BRAVE_PUNCH",
            "WARRIOR_PUNCH",
            "RELIGIOUS_PUNCH",
            "SPY_PUNCH",
            "SUPER_PUNCH",
            "BRAVE_FLINCH",
            "WARRIOR_FLINCH",
            "RELIGIOUS_FLINCH",
            "SPY_FLINCH",
            "SUPER_FLINCH",
            "BRAVE_PUSH",
            "WARRIOR_PUSH",
            "RELIGIOUS_PUSH",
            "SPY_PUSH",
            "SUPER_PUSH",
            "BRAVE_PUSHED",
            "WARRIOR_PUSHED",
            "RELIGIOUS_PUSHED",
            "SPY_PUSHED",
            "SUPER_PUSHED",
            "BRAVE_SIT",
            "WARRIOR_SIT",
            "RELIGIOUS_SIT",
            "SPY_SIT",
            "SUPER_SIT",
            "BRAVE_FLY",
            "WARRIOR_FLY",
            "RELIGIOUS_FLY",
            "SPY_FLY",
            "SUPER_FLY",
            "BRAVE_KICK",
            "WARRIOR_KICK",
            "RELIGIOUS_KICK",
            "SPY_KICK",
            "SUPER_KICK",
            "BRAVE_LAY",
            "WARRIOR_LAY",
            "RELIGIOUS_LAY",
            "SPY_LAY",
            "SUPER_LAY",
            "SHAMEN_LEVITATE",
            "SUPER_FIST_ATTACK",
            "RELIGIOUS_BOOK_OUT",
            "RELIGIOUS_BOOK_IN",
            "RELIGIOUS_PREACH",
            "RELIGIOUS_PREACH_ONE",
            "RELIGIOUS_PREACH_TWO",
            "BRAVE_SET_FIRE",
            "SPY_SET_FIRE",
            "AOD_STAND",
            "AOD_WALK",
            "AOD_FLY",
            "AOD_SLASH",
            "SHAMEN_PUNCH",
            "SHAMEN_FLY",
            "WILD_FLY",
            "FSHAMEN_CAST",
            "BRAVE_ROLL",
            "WARRIOR_ROLL",
            "RELIGIOUS_ROLL",
            "SPY_ROLL",
            "SUPER_ROLL",
            "BRAVE_FALL",
            "WARRIOR_FALL",
            "RELIGIOUS_FALL",
            "SPY_FALL",
            "SUPER_FALL",
            "BRAVE_RISE",
            "WARRIOR_RISE",
            "RELIGIOUS_RISE",
            "SPY_RISE",
            "SUPER_RISE",
            "FSHAMEN_KICK",
            "FSHAMEN_FALL",
            "FSHAMEN_LAY",
            "FSHAMEN_RISE",
            "FSHAMEN_ROLL",
            "WILD_ROLL",
            "BRAVE_CHEER_A",
            "WARRIOR_CHEER_A",
            "RELIGIOUS_CHEER_A",
            "SPY_CHEER_A",
            "SUPER_CHEER_A",
            "BRAVE_CHEER_B",
            "WARRIOR_CHEER_B",
            "RELIGIOUS_CHEER_B",
            "SPY_CHEER_B",
            "SUPER_CHEER_B",
            "BRAVE_CHEER_C",
            "WARRIOR_CHEER_C",
            "RELIGIOUS_CHEER_C",
            "SPY_CHEER_C",
            "SUPER_CHEER_C",
            "BRAVE_PADDLE",
            "WARRIOR_PADDLE",
            "RELIGIOUS_PADDLE",
            "SPY_PADDLE",
            "SUPER_PADDLE",
            "AOD2_STAND",
            "AOD2_FLY",
            "AOD2_WALK",
            "AOD2_SLASH",
            "AOD2_DIE",
            "BRAVE_FLEE",
            "WARRIOR_FLEE",
            "RELIGIOUS_FLEE",
            "SPY_FLEE",
            "SUPER_FLEE",
            "BRAVE_SCRATCH",
            "WARRIOR_PRESS_UP",
            "SUPER_PRESS_UP",
            "SPY_JUGGLE",
            "SHAMAN_STUCK",
            "BRAVE_ELECTRIC",
            "SHAMAN_ELECTRIC",
        };

        // Group and version of the variant elements of rows 13 … 23 (bytes 1 and 2).
        private static readonly byte[] RowGroups = { 0, 0, 2, 3, 2, 2, 0, 2, 3, 2, 2 };
        private static readonly byte[] RowVersions = { 0, 0, 2, 1, 3, 1, 0, 2, 1, 3, 1 };

        // Turns per frame of rows 13 … 23 (byte 3 of the draw table: 1 = one frame every two turns).
        private static readonly byte[] RowTurnsPerFrame = { 1, 1, 1, 1, 1, 2, 2, 2, 2, 2, 2 };

        /// <summary>The animation an entry draws (for a shaman, of the first tribe layer).</summary>
        public static int AnimationOf(int entry) => Animations[Check(entry)];

        /// <summary>The draw-table row of an entry (13 … 23).</summary>
        public static int DrawRowOf(int entry) => Rows[Check(entry)];

        /// <summary>The Script4 name of an entry without its prefix (<c>BRAVE_STAND</c>…), for reports.</summary>
        public static string OriginalNameOf(int entry) => Names[Check(entry)];

        /// <summary>The variant elements a row draws.</summary>
        public static PersonVariant VariantOfRow(int row) => new PersonVariant(RowGroups[CheckRow(row)], RowVersions[CheckRow(row)]);

        /// <summary>Game turns each frame of a row is shown (1 or 2).</summary>
        public static int TurnsPerFrameOfRow(int row) => RowTurnsPerFrame[CheckRow(row)];

        /// <summary>The rows loop: no row of people is played once (byte 4 of the draw table is 0 for all of them).</summary>
        public static bool LoopsOfRow(int row)
        {
            CheckRow(row);
            return true;
        }

        /// <summary>
        /// Shamans are one animation per tribe layer (§4.6): the renderer adds the layer to the animation of every shaman
        /// entry, so the entry's own animation is the one of layer 0. With the layer added, the second tribe's body drew the
        /// rise (45, ten frames) on the ground for its 128 turns. Nor SHAMAN_ELECTRIC: its animation (98) is the last of the
        /// original's own tables; the 1.5 appends its animals there, so a tribe layer drew a bear.
        /// </summary>
        public static bool IsPerTribeAnimation(int entry) =>
            LookOf(entry) == ShamanLook && entry != SoulLayEntry && entry != SoulRiseEntry && entry != ShamanElectricEntry;

        // FSHAMEN_LAY, FSHAMEN_RISE and SHAMAN_ELECTRIC (Script4 S_ANIM 127, 128 and 167).
        private const int SoulLayEntry = 127;
        private const int SoulRiseEntry = 128;
        private const int ShamanElectricEntry = 167;

        /// <summary>The animation an entry draws for a tribe layer (0 … 3, or <see cref="PersonFrameComposer.NoTribeLayer"/>).</summary>
        public static int AnimationFor(int entry, int tribeLayer)
        {
            int animation = AnimationOf(entry);
            return IsPerTribeAnimation(entry) && tribeLayer > 0 ? animation + tribeLayer : animation;
        }

        /// <summary>
        /// Our look of an entry: <c>wild</c>, <c>brave</c>, <c>warrior</c>, <c>preacher</c>, <c>spy</c>, <c>firewarrior</c>,
        /// <c>shaman</c>, <c>angel</c>, or <see cref="CreatureLook"/> for the animals.
        /// </summary>
        public static string LookOf(int entry)
        {
            string name = Names[Check(entry)];
            string prefix = name.Substring(0, name.IndexOf('_'));
            switch (prefix)
            {
                case "WILD": return "wild";
                case "BRAVE": return "brave";
                case "WARRIOR": return "warrior";
                case "RELIGIOUS": return "preacher";
                case "SPY": return "spy";
                case "SUPER": return "firewarrior";
                case "SHAMEN":
                case "SHAMAN":
                case "FSHAMEN": return "shaman";
                case "AOD":
                case "AOD2": return "angel";
                default: return CreatureLook;
            }
        }

        /// <summary>
        /// Our clip name of an entry: the action in lower case with dashes, and <c>walk</c> for the original's RUN
        /// (<c>BRAVE_RUN_WOOD</c> → <c>walk-wood</c>, <c>RELIGIOUS_PREACH_ONE</c> → <c>preach-one</c>).
        /// </summary>
        public static string ClipOf(int entry)
        {
            string name = Names[Check(entry)];
            string action = name.Substring(name.IndexOf('_') + 1);
            string[] words = action.Split('_');
            for (int i = 0; i < words.Length; i++)
            {
                words[i] = words[i] == "RUN" ? "walk" : words[i].ToLowerInvariant();
            }

            return string.Join("-", words);
        }

        /// <summary>The clip name of an animation no entry uses.</summary>
        public static string UnclassifiedClipOf(int animation) => "anim-" + animation;

        private static int Check(int entry)
        {
            if ((uint)entry >= EntryCount)
            {
                throw new ArgumentOutOfRangeException(nameof(entry), entry, "0 … " + (EntryCount - 1));
            }

            return entry;
        }

        private static int CheckRow(int row)
        {
            if (row < FirstRow || row > LastRow)
            {
                throw new ArgumentOutOfRangeException(nameof(row), row, FirstRow + " … " + LastRow);
            }

            return row - FirstRow;
        }
    }
}
