using System;
using Populous.Data.Looks;

namespace Populous.Data.Replays
{
    /// <summary>What a replay was recorded from: everything needed to rebuild the same match, and to refuse one that changed.</summary>
    public sealed class ReplayHeader
    {
        /// <summary>A header.</summary>
        /// <exception cref="ArgumentException">Empty level id, a rate outside 1 … 1000, or an inline level of another id.</exception>
        public ReplayHeader(string gameVersion, string levelId, uint levelHash, ulong seed, int ticksPerSecond, bool cheatsAllowed,
            int? selectionBoxMaxSideUnits = null, MatchTribeLooks looks = null, Populous.Data.Skirmish.SkirmishSetup skirmish = null, bool spectating = false,
            Populous.Data.Levels.LevelDefinition level = null)
        {
            Looks = looks;
            Spectating = spectating;
            if (level != null && level.Id != levelId)
            {
                throw new ArgumentException("the inline level is \"" + level.Id + "\", the header names \"" + levelId + "\"", nameof(level));
            }

            Level = level;
            Skirmish = skirmish;
            if (selectionBoxMaxSideUnits < 0)
            {
                throw new ArgumentException("the selection box limit is 0 (none) or more", nameof(selectionBoxMaxSideUnits));
            }

            SelectionBoxMaxSideUnits = selectionBoxMaxSideUnits;
            if (string.IsNullOrEmpty(levelId))
            {
                throw new ArgumentException("a replay names its level", nameof(levelId));
            }

            if (ticksPerSecond < 1 || ticksPerSecond > 1000)
            {
                throw new ArgumentException("the tick rate is 1 … 1000", nameof(ticksPerSecond));
            }

            GameVersion = gameVersion ?? string.Empty;
            LevelId = levelId;
            LevelHash = levelHash;
            Seed = seed;
            TicksPerSecond = ticksPerSecond;
            CheatsAllowed = cheatsAllowed;
        }

        /// <summary>
        /// The skirmish setup the level was built from (plan F19.5.7), or null for an ordinary level: a replay rebuilds the
        /// level with the same builder and checks <see cref="LevelHash"/>.
        /// </summary>
        public Populous.Data.Skirmish.SkirmishSetup Skirmish { get; }

        /// <summary>Version of the game that recorded it (informative).</summary>
        public string GameVersion { get; }

        /// <summary>Id of the level played.</summary>
        public string LevelId { get; }

        /// <summary>Hash of the level's content when recorded: a changed level is refused.</summary>
        public uint LevelHash { get; }

        /// <summary>Seed of the gameplay random stream.</summary>
        public ulong Seed { get; }

        /// <summary>Ticks per second of the match.</summary>
        public int TicksPerSecond { get; }

        /// <summary>Whether cheats were allowed.</summary>
        public bool CheatsAllowed { get; }

        /// <summary>The match option that replaced the rule's selection box limit (plan F6, D24); null = the rule's.</summary>
        public int? SelectionBoxMaxSideUnits { get; }

        /// <summary>
        /// True when every tribe was played by the computer and the local player only watched (plan F19.7 P15): the replay
        /// plays back under the spectator's director. The AI is not rebuilt: its orders are in the recorded commands.
        /// </summary>
        public bool Spectating { get; }

        /// <summary>
        /// The level itself when it cannot be read back by its id (a generated or trimmed map, plan F19.7 P15), or null:
        /// the level is the baked one named <see cref="LevelId"/>, or the one <see cref="Skirmish"/> builds.
        /// </summary>
        public Populous.Data.Levels.LevelDefinition Level { get; }

        /// <summary>The tribes' looks the match was played with (plan F19.4); null in files before version 3 (= classic).</summary>
        public MatchTribeLooks Looks { get; }
    }
}
