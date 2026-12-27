using System.Collections.Generic;
using Populous.AI;
using Populous.App.Matches;
using Populous.Core.Diagnostics;
using Populous.Data.Definitions;
using Populous.Data.Levels;
using Populous.Data.Saving;
using Populous.Data.Skirmish;
using Populous.Presentation.Cameras;
using Populous.Simulation.Replays;

namespace Populous.App.Viewer
{
    /// <summary>What <see cref="ViewerSaves"/> needs from the scene that shows the match (plan F17.3 S.6).</summary>
    internal interface IViewerSaveHost
    {
        /// <summary>The baked game definitions; null when they are missing.</summary>
        GameDefinitions Definitions { get; }

        /// <summary>The AI setup the matches are built with, or null.</summary>
        AiSetup AiSetup { get; }

        /// <summary>The level on screen.</summary>
        LevelDefinition Level { get; }

        /// <summary>The runner of the match on screen.</summary>
        MatchRunner Runner { get; }

        /// <summary>The planet camera.</summary>
        PlanetCamera Camera { get; }

        /// <summary>The screenshot of the game view for the next save (JPG, <see cref="Saving.SaveScreenshot"/>), or null.</summary>
        byte[] Screenshot { get; }

        /// <summary>Skirmish or single level.</summary>
        SaveMode SaveMode { get; }

        /// <summary>The local player's tribe (raw), 0 when spectating.</summary>
        int LocalTribe { get; }

        /// <summary>True when every tribe is played by the computer.</summary>
        bool Spectating { get; }

        /// <summary>The computer seats of a skirmish, or null.</summary>
        IReadOnlyList<AiSeat> AiSeats { get; }

        /// <summary>The recording of the match, or null.</summary>
        ReplayRecorder Recorder { get; }

        /// <summary>The messages of the HUD, or null.</summary>
        MatchMessages Messages { get; }

        /// <summary>The HUD's side panel, or null.</summary>
        Populous.UI.Hud.Panel.SidePanelPresenter Panel { get; }

        /// <summary>Why the match cannot be saved now (a text key: intro, end of the match, replay), or null.</summary>
        string CannotSave { get; }

        /// <summary>The log.</summary>
        ILog Log { get; }
    }
}
