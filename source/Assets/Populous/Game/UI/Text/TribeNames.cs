using System.Globalization;
using Populous.Core.Identity;

namespace Populous.UI.Text
{
    /// <summary>
    /// The two names of each tribe, keys of the <c>Ui</c> table: the colour name of its default colour (<c>ui.tribe.N</c>:
    /// Blue, Red, Yellow, Green, Cyan, Magenta, Orange, Maroon; translated) and its tribal name (<c>ui.tribe.N.tribal</c>:
    /// Ikani, Dakini, Chumara, Matak, Nuvari, Zuleka, Tarumi, Koruk; the same in every language). Keys are built once; index 0
    /// is Neutral (<c>ui.tribe.0</c>).
    /// </summary>
    public static class TribeNames
    {
        private static readonly TextKey[] ColourKeys = Build(string.Empty);
        private static readonly TextKey[] TribalKeys = Build(".tribal");

        /// <summary>True for a playable tribe's raw id (1 … <see cref="TribeId.MaxTribes"/>).</summary>
        public static bool IsPlayable(int tribe) => tribe >= 1 && tribe <= TribeId.MaxTribes;

        /// <summary>The key of tribe <paramref name="tribe"/>'s colour name (0 or out of range: Neutral's).</summary>
        public static TextKey Colour(int tribe) => ColourKeys[IsPlayable(tribe) ? tribe : 0];

        /// <summary>The key of tribe <paramref name="tribe"/>'s tribal name (0 or out of range: Neutral's).</summary>
        public static TextKey Tribal(int tribe) => TribalKeys[IsPlayable(tribe) ? tribe : 0];

        private static TextKey[] Build(string suffix)
        {
            var keys = new TextKey[TribeId.MaxTribes + 1];
            for (int raw = 0; raw <= TribeId.MaxTribes; raw++)
            {
                keys[raw] = TextKey.Ui("ui.tribe." + raw.ToString(CultureInfo.InvariantCulture) + suffix);
            }

            return keys;
        }
    }
}
