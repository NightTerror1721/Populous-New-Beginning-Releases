using Populous.App.Matches;
using Populous.Core.Diagnostics;
using Populous.Data.Definitions;
using Populous.Data.Levels;
using Populous.Presentation.Cameras;
using Populous.Simulation.Commands;
using Populous.Simulation.Matches;

namespace Populous.App.Viewer
{
    /// <summary>
    /// What the viewer's development tools (<see cref="ViewerReplays"/>, <see cref="ViewerBenchmark"/>) need from the scene
    /// that shows the match: its definitions, the match on screen and a way to show another one.
    /// </summary>
    internal interface IViewerHost
    {
        /// <summary>The baked game definitions; null when they are missing.</summary>
        GameDefinitions Definitions { get; }

        /// <summary>The level on screen; null before the first one.</summary>
        LevelDefinition Level { get; }

        /// <summary>True when every tribe of the match on screen is played by the computer and the player only watches.</summary>
        bool Spectating { get; }

        /// <summary>The runner of the match on screen.</summary>
        MatchRunner Runner { get; }

        /// <summary>The command sink of the match on screen.</summary>
        CommandSink Sink { get; }

        /// <summary>The planet camera.</summary>
        PlanetCamera Camera { get; }

        /// <summary>The people's views; null when people are not drawn.</summary>
        PeopleViews People { get; }

        /// <summary>The log.</summary>
        ILog Log { get; }

        /// <summary>The debug panel's status line.</summary>
        string Status { set; }

        /// <summary>
        /// Plays the match on screen again from tick 0 on a new seed, as it was set up (level or skirmish setup, its computer
        /// seats, watched or played), so a replay can record it; <paramref name="inlineLevel"/>: the level cannot be read back
        /// by its id and goes in the replay. False with <paramref name="refusal"/> for a match with no setup to play again (a
        /// benchmark, a replay).
        /// </summary>
        bool RestartForRecording(out bool inlineLevel, out string refusal);

        /// <summary>Shows and runs <paramref name="match"/>, played by nobody (a benchmark): any recording or replay of the previous match ends.</summary>
        void Run(Match match, LevelDefinition level, long gridMs);

        /// <summary>Shows and runs a replay's <paramref name="match"/>; <paramref name="spectating"/>: under the spectator's director (F19.7 P15).</summary>
        void RunReplay(Match match, LevelDefinition level, bool spectating);

        /// <summary>
        /// Development mode (plan F19.7 P16): the director of the watched match on screen also shows <paramref name="incidents"/>
        /// (an AI league game's); false when no match is watched.
        /// </summary>
        bool ShowIncidents(Populous.Data.Spectator.LeagueIncidentFile incidents);

        /// <summary>Marks <paramref name="levelId"/> as the selected level of the list (null: none).</summary>
        void Select(string levelId);

        /// <summary>Drops the console commands of the match on screen (nothing may change a replay's match).</summary>
        void DropConsoles();
    }
}
