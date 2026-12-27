using System.Globalization;
using Populous.Core.Identity;
using Populous.UI.Text;

namespace Populous.UI.Hud
{
    /// <summary>The rows and lines of the level status panel (the original's own texts).</summary>
    public static class LevelStatusRows
    {
        /// <summary>Rows.</summary>
        public const int Count = 10;

        /// <summary>First text of the rows (741 Fights Won … 750 Vaults of Knowledge Raided).</summary>
        public const int FirstText = 741;

        private const int StatusText = 735;
        private const int WonText = 736;
        private const int LostText = 737;
        private const int OnGoingText = 738;
        private const int TimeText = 740;
        private const int PlayerText = 287;

        /// <summary>True when a gap goes before <paramref name="row"/> (the table's fourth byte).</summary>
        public static bool GapBefore(int row) => row == 0 || row == 2 || row == 6 || row == 9;

        /// <summary>The name of <paramref name="row"/>.</summary>
        public static string Name(ITextSource text, int row) => Original(text, FirstText + row);

        /// <summary>"Time Taken".</summary>
        public static string TimeName(ITextSource text) => Original(text, TimeText);

        /// <summary>"Player 1.  Blue": the tribe's seat and its name.</summary>
        public static string Player(ITextSource text, TribeId tribe)
        {
            string name = TribeNames.IsPlayable(tribe.Raw) ? text.Get(TribeNames.Colour(tribe.Raw)) : string.Empty;
            return Original(text, PlayerText) + " " + tribe.Raw.ToString(CultureInfo.InvariantCulture) + ".  " + name;
        }

        /// <summary>"Level Status: On Going" (Completed, Failed).</summary>
        public static string Status(ITextSource text, int result)
        {
            int state = OnGoingText;
            if (result != 0)
            {
                state = result > 0 ? WonText : LostText;
            }

            return Original(text, StatusText) + ": " + Original(text, state);
        }

        /// <summary>Hours, minutes and seconds, two digits each (%2.2ld:%2.2ld:%2.2ld).</summary>
        public static string Clock(long seconds) => string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}:{2:00}", seconds / 3600, seconds / 60 % 60, seconds % 60);

        private static string Original(ITextSource text, int id) => text.Get(OriginalText.Id(id));
    }
}
