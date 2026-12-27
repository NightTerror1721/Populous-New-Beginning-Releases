using Populous.Core.Identity;

namespace Populous.UI.Hud
{
    /// <summary>What <see cref="LevelStatusPanel"/> and the end screen show of the match (the original's summary
    /// panel).</summary>
    public interface ILevelStatus
    {
        /// <summary>Grows when a counter or a find changes.</summary>
        int Version { get; }

        /// <summary>The level's name.</summary>
        string LevelName { get; }

        /// <summary>1 won, −1 lost, 0 on going.</summary>
        int Result { get; }

        /// <summary>Seconds played (they stop at the end).</summary>
        long Seconds { get; }

        /// <summary>Counter <paramref name="row"/> (0 … 9, <see cref="LevelStatusRows"/>) of <paramref name="tribe"/>.</summary>
        int Count(TribeId tribe, int row);

        /// <summary>Things the level gives for good: one box each.</summary>
        int Finds { get; }

        /// <summary>The icons of what <paramref name="tribe"/> found for good, spells first; the boxes left over are "?".</summary>
        int Found(TribeId tribe, string[] icons);
    }
}
