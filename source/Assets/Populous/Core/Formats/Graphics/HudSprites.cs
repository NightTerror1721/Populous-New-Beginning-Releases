using System.Collections.Generic;

namespace Populous.Formats.Graphics
{
    /// <summary>
    /// The in-game HUD's sprites of <c>data/hfx0-0.dat</c> (palette <c>pal0-0.dat</c>) under our names: the importer writes
    /// each to a PNG of that name and the HUD asks for names only. 9-slices are listed TL, T, TR, L, C, R, BL, B, BR and
    /// written as <c>name-0</c> … <c>name-8</c>; <see cref="NoPiece"/> marks a hollow centre.
    /// </summary>
    public static class HudSprites
    {
        /// <summary>The bank.</summary>
        public const string HfxBank = "HFX0-0.DAT";

        /// <summary>A missing piece (hollow 9-slice).</summary>
        public const int NoPiece = 0;

        /// <summary>9-slices by our name (Populous.UI.Theme.HudPieces).</summary>
        public static readonly IReadOnlyDictionary<string, int[]> Nines = new Dictionary<string, int[]>
        {
            ["panel-block"] = new[] { 701, 703, 702, 704, 706, 705, 559, 562, 560 },
            ["page-frame"] = new[] { 707, 709, 708, 710, NoPiece, 711, 559, 562, 560 },
            ["tab-frame"] = new[] { 740, 744, 741, 746, 748, 747, 742, 745, 743 },
            ["tab-frame-hover"] = new[] { 758, 762, 759, 764, 766, 765, 760, 763, 761 },
            ["tab-frame-held"] = new[] { 749, 753, 750, 755, 757, 756, 751, 754, 752 },
            ["map-frame"] = new[] { 690, 694, 691, 696, NoPiece, 697, 692, 695, 693 },
            ["toggle-frame"] = new[] { 767, 771, 768, 773, 775, 774, 769, 772, 770 },
            ["toggle-frame-hover"] = new[] { 776, 780, 777, 782, 784, 783, 778, 781, 779 },
            ["toggle-frame-on"] = new[] { 785, 789, 786, 791, 793, 792, 787, 790, 788 },
            ["small-frame"] = new[] { 1005, 1009, 1006, 1011, 1013, 1012, 1007, 1010, 1008 },
            ["small-frame-hover"] = new[] { 996, 1000, 997, 1002, 1004, 1003, 998, 1001, 999 },
            ["small-frame-held"] = new[] { 1014, 1018, 1015, 1020, 1022, 1021, 1016, 1019, 1017 },
            // The shaman box.
            ["shaman-frame"] = new[] { 713, 717, 714, 719, 721, 720, 715, 718, 716 },
            ["shaman-frame-held"] = new[] { 722, 726, 723, 728, 730, 729, 724, 727, 725 },
            // Tribe colour boxes (header widgets 6–11): blue, red, yellow, green; each set is rest, then hover at +9, then held
            // at +18.
            ["tribe-frame-0"] = Tribe(879),
            ["tribe-frame-1"] = Tribe(906),
            ["tribe-frame-2"] = Tribe(933),
            ["tribe-frame-3"] = Tribe(960),
            ["tribe-frame-0-hover"] = Tribe(888),
            ["tribe-frame-1-hover"] = Tribe(915),
            ["tribe-frame-2-hover"] = Tribe(942),
            ["tribe-frame-3-hover"] = Tribe(969),
            ["tribe-frame-0-held"] = Tribe(897),
            ["tribe-frame-1-held"] = Tribe(924),
            ["tribe-frame-2-held"] = Tribe(951),
            ["tribe-frame-3-held"] = Tribe(978),
            ["button-frame"] = new[] { 821, 825, 822, 827, 829, 828, 823, 826, 824 },
            ["button-frame-hover"] = new[] { 830, 834, 831, 836, 838, 837, 832, 835, 833 },
            ["button-frame-held"] = new[] { 839, 843, 840, 845, 847, 846, 841, 844, 842 },
            // The spells page's off buttons (SpellUiSprites "frame-unavailable*": 510 rest, 519 hover, 528 held).
            ["button-frame-off"] = new[] { 510, 514, 511, 516, 518, 517, 512, 515, 513 },
            ["button-frame-off-hover"] = new[] { 519, 523, 520, 525, 527, 526, 521, 524, 522 },
            ["button-frame-off-held"] = new[] { 528, 532, 529, 534, 536, 535, 530, 533, 531 },
            ["slot-frame"] = new[] { 794, 798, 795, 800, 802, 801, 796, 799, 797 },
            ["slot-frame-hover"] = new[] { 803, 807, 804, 809, 811, 810, 805, 808, 806 },
            ["slot-frame-held"] = new[] { 812, 816, 813, 818, 820, 819, 814, 817, 815 },
            ["bar-well"] = new[] { 1014, 1018, 1015, 1020, NoPiece, 1021, 1016, 1019, 1017 },
            ["tooltip-frame"] = new[] { 591, 595, 592, 597, NoPiece, 598, 593, 596, 594 },
        };

        /// <summary>Single sprites by our name.</summary>
        public static readonly IReadOnlyDictionary<string, int> Singles = new Dictionary<string, int>
        {
            ["panel-tile"] = 700,
            // The scanner's fight mark (in the original: internal model 8, crossed swords 19 × 14, blinking).
            ["scanner-fight"] = 59,
            ["page-tile"] = 712,
            ["parchment"] = 1462,
            ["question"] = 1056,
            ["building-question"] = 1055,
            ["pip-charge"] = 54,
            ["pip-empty"] = 55,
            ["pip-bonus"] = 65,
            ["pip-unavailable"] = 66,
            ["pip-unavailable-pressed"] = 67,
            ["pip-empty-pressed"] = 68,
            ["tab-buildings"] = 676,
            ["tab-buildings-lit"] = 677,
            ["tab-spells"] = 678,
            ["tab-spells-lit"] = 679,
            ["tab-followers"] = 680,
            ["tab-followers-lit"] = 681,
            ["shaman"] = 664,
            ["shaman-lit"] = 665,
            ["count-brave"] = 666,
            ["count-brave-lit"] = 667,
            ["count-warrior"] = 668,
            ["count-warrior-lit"] = 669,
            ["count-firewarrior"] = 670,
            ["count-firewarrior-lit"] = 671,
            ["count-preacher"] = 672,
            ["count-preacher-lit"] = 673,
            ["count-spy"] = 674,
            ["count-spy-lit"] = 675,
            ["query"] = 105,
            ["query-lit"] = 106,
            ["toggle-world"] = 875,
            ["toggle-world-lit"] = 876,
            ["toggle-screen"] = 877,
            ["toggle-screen-lit"] = 878,
            ["row-selected"] = 639,
            ["row-idle"] = 641,
            ["row-housed"] = 643,
            ["row-busy"] = 645,
            ["row-balloons"] = 647,
            ["row-boats"] = 653,
            ["row-selected-lit"] = 640,
            ["row-idle-lit"] = 642,
            ["row-housed-lit"] = 644,
            ["row-busy-lit"] = 646,
            ["row-balloons-lit"] = 648,
            ["row-boats-lit"] = 654,
            // Follower page cells' silhouettes (in the original: 1083 + row + 1; boats 655).
            ["cell-selected"] = 1084,
            ["cell-idle"] = 1085,
            ["cell-housed"] = 1086,
            ["cell-busy"] = 1087,
            ["cell-balloons"] = 1088,
            ["cell-boats"] = 655,
            ["message-narrative"] = 171,
            ["message-worship"] = 172,
            ["message-information"] = 174,
            ["message-objective"] = 175,
            ["message-battle"] = 176,
            ["message-location"] = 177,
            ["message-shots"] = 178,
            ["message-preach"] = 179,
            // The message box's slab of 16 × 16 tiles: corners, edges alternating by column / row parity, and the interior's 2
            // × 2 checker (1462 + rowParity + 2 · colParity).
            ["message-box-tl"] = 1450,
            ["message-box-tr"] = 1451,
            ["message-box-bl"] = 1452,
            ["message-box-br"] = 1453,
            ["message-box-top-0"] = 1454,
            ["message-box-top-1"] = 1455,
            ["message-box-bottom-0"] = 1456,
            ["message-box-bottom-1"] = 1457,
            ["message-box-left-0"] = 1458,
            ["message-box-left-1"] = 1459,
            ["message-box-right-0"] = 1460,
            ["message-box-right-1"] = 1461,
            ["message-box-fill-0"] = 1462,
            ["message-box-fill-1"] = 1463,
            ["message-box-fill-2"] = 1464,
            ["message-box-fill-3"] = 1465,
        };

        /// <summary>Prefix of the info popups' sprites (<see cref="HfxSprites.Info"/>) in the HUD's set: <c>info-house</c>.</summary>
        public const string InfoPrefix = "info-";

        // A tribe box's bank order is TL, TR, BL, BR, T, B, L, R, C.
        private static int[] Tribe(int first) => new[]
        {
            first, first + 4, first + 1, first + 6, first + 8, first + 7, first + 2, first + 5, first + 3,
        };

        /// <summary>
        /// Every (name, hfx index) to import: the singles, the info popups' sprites (<see cref="InfoPrefix"/>), then each 9-slice's
        /// pieces as <c>name-k</c>.
        /// </summary>
        public static IEnumerable<(string Name, int Index)> All()
        {
            foreach (KeyValuePair<string, int> single in Singles)
            {
                yield return (single.Key, single.Value);
            }

            foreach (KeyValuePair<string, int> info in HfxSprites.Info)
            {
                yield return (InfoPrefix + info.Key, info.Value);
            }

            foreach (KeyValuePair<string, int[]> nine in Nines)
            {
                for (int k = 0; k < nine.Value.Length; k++)
                {
                    if (nine.Value[k] != NoPiece)
                    {
                        yield return (nine.Key + "-" + k, nine.Value[k]);
                    }
                }
            }
        }
    }
}
