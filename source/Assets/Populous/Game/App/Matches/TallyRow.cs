namespace Populous.App.Matches
{
    /// <summary>The counters of <see cref="MatchTally"/>, in the original's order (texts 741 … 750).</summary>
    public enum TallyRow
    {
        /// <summary>Fights that ended with the tribe standing.</summary>
        FightsWon = 0,

        /// <summary>Its people killed by a blow in a fight.</summary>
        FightsLost = 1,

        /// <summary>Enemy tribes gone.</summary>
        EnemyTribesDestroyed = 2,

        /// <summary>Enemy people it killed (shamans apart).</summary>
        EnemyFollowersKilled = 3,

        /// <summary>Enemy buildings it was the last to harm before they fell.</summary>
        EnemyBuildingsDestroyed = 4,

        /// <summary>Enemy shamans it killed.</summary>
        EnemyShamanKills = 5,

        /// <summary>Its people dead (shamans apart).</summary>
        OwnFollowersLost = 6,

        /// <summary>Its buildings destroyed.</summary>
        OwnBuildingsDestroyed = 7,

        /// <summary>Deaths of its shaman.</summary>
        OwnShamanDeaths = 8,

        /// <summary>Things it found for good (a vault's or any discovery's).</summary>
        VaultsRaided = 9,
    }
}
