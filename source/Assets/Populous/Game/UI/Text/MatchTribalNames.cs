using Populous.Core.Identity;
using Populous.Data.Levels;
using Populous.Data.Looks;

namespace Populous.UI.Text
{
    /// <summary>
    /// The tribal names of one match: a level's own name for a tribe (<see cref="LevelTribe.Name"/>, campaigns and other modes)
    /// wins; otherwise the tribal name of the shaman the tribe plays with (a skirmish seat's chosen shaman: shaman design N →
    /// <c>ui.tribe.N.tribal</c>). Built once per match from data every save already holds (the level and the looks), so old
    /// saves get names too. Immutable.
    /// </summary>
    public sealed class MatchTribalNames
    {
        private readonly string[] _own = new string[TribeId.MaxTribes + 1];
        private readonly int[] _shaman = new int[TribeId.MaxTribes + 1];

        private MatchTribalNames()
        {
        }

        /// <summary>Each tribe keeps its own shaman's name (no level, classic looks).</summary>
        public static MatchTribalNames Classic { get; } = Of(null, null);

        /// <summary>The names of a match on <paramref name="level"/> (null: none of its own) with <paramref name="looks"/> (null: classic).</summary>
        public static MatchTribalNames Of(LevelDefinition level, MatchTribeLooks looks)
        {
            var names = new MatchTribalNames();
            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                TribeId tribe = TribeId.FromRaw(raw);
                names._shaman[raw] = looks != null ? looks.Get(tribe).ShamanDesign : raw;
                names._own[raw] = level?.FindTribe(tribe)?.Name;
            }

            return names;
        }

        /// <summary>The level's own name of <paramref name="tribe"/>, or null when it takes its shaman's.</summary>
        public string OwnName(int tribe) => TribeNames.IsPlayable(tribe) ? _own[tribe] : null;

        /// <summary>The key of the shaman's tribal name of <paramref name="tribe"/> (Neutral's out of range).</summary>
        public TextKey ShamanKey(int tribe) => TribeNames.Tribal(TribeNames.IsPlayable(tribe) ? _shaman[tribe] : 0);

        /// <summary>
        /// Tribe <paramref name="tribe"/>'s tribal name from <paramref name="text"/>, or null for no playable tribe or
        /// when the text is missing.
        /// </summary>
        public string Get(int tribe, ITextSource text)
        {
            if (!TribeNames.IsPlayable(tribe))
            {
                return null;
            }

            string own = _own[tribe];
            if (own != null)
            {
                return own;
            }

            TextKey key = ShamanKey(tribe);
            string name = text?.Get(key);
            return string.IsNullOrEmpty(name) || name == key.Entry ? null : name;
        }
    }
}
