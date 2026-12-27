using System.Collections.Generic;
using Populous.Input.Players;
using Populous.Presentation.Looks;
using UnityEngine;

namespace Populous.App.Viewer
{
    /// <summary>What the viewer's debug panel (<see cref="ViewerDebugPanel"/>) shows and switches besides <see cref="IViewerHost"/>.</summary>
    internal interface IViewerPanelHost : IViewerHost
    {
        /// <summary>The baked level ids of the list.</summary>
        IReadOnlyList<string> Levels { get; }

        /// <summary>The selected level's index in <see cref="Levels"/>, or -1.</summary>
        int Selected { get; }

        /// <summary>Shows level <paramref name="index"/> of <see cref="Levels"/>.</summary>
        void Load(int index);

        /// <summary>Shows the selected level with up to <see cref="ViewerDebugPanel.StressPeople"/> more braves.</summary>
        void LoadStress();

        /// <summary>True when an all-AI match can start (definitions and AI parameters baked).</summary>
        bool CanSpectate { get; }

        /// <summary>Shows the selected level with every tribe played by the AI (spectator mode, plan F15.12).</summary>
        void Spectate();

        /// <summary>Shows a generated skirmish map of <paramref name="tribes"/> AI tribes (spectator mode).</summary>
        void LoadSkirmish(Populous.AI.Bench.SkirmishShape shape, Populous.Core.Spatial.MapSize size, int tribes);

        /// <summary>The procedural map types (plan F19.6), empty when the generation content is missing.</summary>
        System.Collections.Generic.IReadOnlyList<string> MapTypeIds { get; }

        /// <summary>Shows a procedural map (plan F19.6) of type <paramref name="typeId"/> with every tribe played by the AI.</summary>
        void LoadProcedural(string typeId, Populous.Core.Spatial.MapSize size, int tribes);

        /// <summary>
        /// The tribes' look overrides of the next level or skirmish loaded (plan F19.4.5; index = tribe − 1, null = the level's
        /// look), applied over the level's own as a setup's.
        /// </summary>
        Populous.Data.Looks.TribeLookOverride[] LookOverrides { get; }

        /// <summary>The colours a look can name (<c>colours.json</c>, in its order); empty without it.</summary>
        System.Collections.Generic.IReadOnlyList<string> ColourIds { get; }

        /// <summary>The AI inspector shows (it needs a match with AI).</summary>
        bool InspectorVisible { get; set; }

        /// <summary>The models' views; null when models are not drawn.</summary>
        ModelViews Models { get; }

        /// <summary>The camera that draws the 3D view.</summary>
        Camera ViewCamera { get; }

        /// <summary>The replays' controls.</summary>
        ViewerReplays Replays { get; }

        /// <summary>The terrain look on screen.</summary>
        TerrainLook Look { get; }

        /// <summary>Switches the look live (the level is rebuilt, the camera stays where it is).</summary>
        void SwitchLook(TerrainLook look);

        /// <summary>The running match's seed.</summary>
        ulong Seed { get; }

        /// <summary>The tick the land last changed at, or -1.</summary>
        long LastLandChangeTick { get; }

        /// <summary>The local player's line (tribe, selected, pointer), or null without a player.</summary>
        string PlayerLine { get; }

        /// <summary>The local player's settings (Stay Selected).</summary>
        PlayerSettings PlayerSettings { get; }

        /// <summary>True while the developer console is open (the panel then moves to the right edge).</summary>
        bool ConsoleOpen { get; }

        /// <summary>The right edge of the HUD's side panel, in pixels.</summary>
        float HudRight { get; }
    }
}
