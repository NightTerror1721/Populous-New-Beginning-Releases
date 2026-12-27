using System;
using System.Collections.Generic;
using System.Text;

namespace Populous.Formats.Text
{
    /// <summary>
    /// Reads an original language file (<c>language/langNN.dat</c>): UTF-16LE strings, each ended by a 0 unit, indexed from 0
    /// (lang00 English, lang04 Spanish …). In the strings <c>{}</c> stands for the left mouse button and <c>|}</c> for the
    /// right one (drawn as mouse icons by the game's font).
    /// </summary>
    public static class LanguageFileReader
    {
        /// <summary>The strings of <paramref name="file"/>.</summary>
        public static IReadOnlyList<string> Read(ReadOnlySpan<byte> file)
        {
            var strings = new List<string>();
            int start = 0;
            for (int i = 0; i + 1 < file.Length; i += 2)
            {
                if (file[i] == 0 && file[i + 1] == 0)
                {
                    strings.Add(Encoding.Unicode.GetString(file.Slice(start, i - start).ToArray()));
                    start = i + 2;
                }
            }

            if (start < file.Length - 1)
            {
                strings.Add(Encoding.Unicode.GetString(file.Slice(start, (file.Length - start) & ~1).ToArray()));
            }

            return strings;
        }

        /// <summary>The hover tooltip of an own building or person, or of a spell button (<c>spell-{id}</c>): its string index in the language files.</summary>
        public static readonly IReadOnlyDictionary<string, int> Tooltips = new Dictionary<string, int>
        {
            ["shaman"] = 902,
            ["brave"] = 903,
            ["warrior"] = 904,
            ["firewarrior"] = 905,
            ["preacher"] = 906,
            ["spy"] = 907,
            ["hut"] = 908,
            ["hut-2"] = 909,
            ["hut-3"] = 910,
            ["tower"] = 911,
            ["warrior-training"] = 912,
            ["temple"] = 913,
            ["spy-training"] = 914,
            ["firewarrior-training"] = 915,
            ["boathouse"] = 916,
            ["balloon-hut"] = 917,

            // The spell panel's buttons (widget +22) and a spell not available yet (834).
            ["spell-blast"] = 814,
            ["spell-lightning"] = 815,
            ["spell-whirlwind"] = 816,
            ["spell-insect-plague"] = 817,
            ["spell-invisibility"] = 818,
            ["spell-hypnotism"] = 819,
            ["spell-firestorm"] = 820,
            ["spell-ghost-army"] = 821,
            ["spell-erosion"] = 822,
            ["spell-swamp"] = 823,
            ["spell-land-bridge"] = 824,
            ["spell-angel-of-death"] = 825,
            ["spell-earthquake"] = 826,
            ["spell-flatten"] = 827,
            ["spell-volcano"] = 828,
            ["spell-convert"] = 829,
            ["spell-shield"] = 830,
            ["spell-teleport"] = 831,
            ["spell-armageddon"] = 832,
            ["spell-bloodlust"] = 833,
            ["spell-unavailable"] = 834,
        };
    }
}
