using System.Collections.Generic;
using Populous.App.Matches;
using Populous.Data.Saving;
using Populous.Data.Skirmish;
using Populous.Simulation.Replays;

namespace Populous.App.Saving
{
    /// <summary>
    /// What the app knows about a match that the match does not (plan F17.3 S.5/S.6): mode, who plays, build and content,
    /// the parts that save themselves, the replay being recorded and the pictures. <see cref="MatchSaves.Capture"/> reads it.
    /// </summary>
    public sealed class SaveContext
    {
        /// <summary>Skirmish, campaign or single level.</summary>
        public SaveMode Mode { get; set; } = SaveMode.Skirmish;

        /// <summary>Manual, quick or auto.</summary>
        public SaveOrigin Origin { get; set; } = SaveOrigin.Manual;

        /// <summary>Title shown in the list; the file name when empty.</summary>
        public string Title { get; set; } = string.Empty;

        /// <summary>The player's note.</summary>
        public string Note { get; set; } = string.Empty;

        /// <summary>The level's name as the player saw it.</summary>
        public string LevelName { get; set; } = string.Empty;

        /// <summary>The build's version (<c>Application.version</c>).</summary>
        public string GameVersion { get; set; } = string.Empty;

        /// <summary>Fingerprint of the content the match runs with (<see cref="ContentFingerprint"/>).</summary>
        public string ContentFingerprint { get; set; } = string.Empty;

        /// <summary>Identity of the build's simulation code (<see cref="BuildIdentity"/>).</summary>
        public string Build { get; set; } = string.Empty;

        /// <summary>Mods active in the match (none yet: F19.3).</summary>
        public IReadOnlyList<SaveModInfo> Mods { get; set; } = System.Array.Empty<SaveModInfo>();

        /// <summary>The local player's tribe (raw 1-8), or 0.</summary>
        public int LocalTribe { get; set; }

        /// <summary>Every tribe is played by the computer.</summary>
        public bool Spectating { get; set; }

        /// <summary>The computer seats of a skirmish, or null (the level's computer tribes).</summary>
        public IReadOnlyList<AiSeat> AiSeats { get; set; }

        /// <summary>The replay being recorded, or null.</summary>
        public ReplayRecorder Replay { get; set; }

        /// <summary>The app parts (camera, messages, session, stats…).</summary>
        public IReadOnlyList<IMatchSavePart> Parts { get; set; } = System.Array.Empty<IMatchSavePart>();

        /// <summary>Population samples (L7), or null.</summary>
        public MatchStatsRecorder Stats { get; set; }

        /// <summary>Minimap picture (PNG), or null.</summary>
        public byte[] Minimap { get; set; }

        /// <summary>Screenshot (JPG), or null.</summary>
        public byte[] Screenshot { get; set; }
    }
}
