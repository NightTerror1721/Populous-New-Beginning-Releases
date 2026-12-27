using System.Collections.Generic;
using Populous.Data.Levels;
using Populous.Data.Replays;

namespace Populous.Data.Saving
{
    /// <summary>
    /// A save file in memory (plan F17.3 §3.3): header, how the match was set up, the built level, the simulation state
    /// (world, commands, systems and AI as <c>MatchSaving</c> captured them), the replay so far and the app's own parts.
    /// The file is a BinJson2 container with one section each (<see cref="SaveSerializer"/>), so the header reads alone.
    /// </summary>
    public sealed class SaveDocument
    {
        /// <summary>What the Load panel shows.</summary>
        public SaveHeader Header { get; set; } = new SaveHeader();

        /// <summary>
        /// The match setup that is not the level: seed, tick rate, cheats, selection limit, tribe looks, skirmish setup.
        /// Same record as a replay's header (a save is also a point of the match's replay).
        /// </summary>
        public ReplayHeader Setup { get; set; }

        /// <summary>Who plays (skirmish or single level).</summary>
        public SaveMatchData Match { get; set; } = new SaveMatchData();

        /// <summary>The level as built for the match (D4: a save survives level file or generator changes).</summary>
        public LevelDefinition Level { get; set; }

        /// <summary>The simulation state (<c>MatchSaving.Capture</c>), uncompressed; null on the solar-system view.</summary>
        public byte[] State { get; set; }

        /// <summary>The match's replay from tick 0 up to the save, or null when the match was not recorded.</summary>
        public ReplayDocument Replay { get; set; }

        /// <summary>The app's parts (camera, messages, session, stats…) by part id, each its own bytes.</summary>
        public Dictionary<string, byte[]> AppParts { get; } = new Dictionary<string, byte[]>();

        /// <summary>Sections of a newer build, kept as read.</summary>
        public List<SaveSection> Unknown { get; } = new List<SaveSection>();
    }
}
