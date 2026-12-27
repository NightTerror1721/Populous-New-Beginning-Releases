using Populous.Simulation.Commands;
using Populous.UI.Hud.Ports;
using Populous.UI.Hud.Rendering;
using Populous.UI.Theme;

namespace Populous.UI.Hud
{
    /// <summary>
    /// Everything a presenter may use (plan F13.1): the read-only world, the theme and the scale, the command sink and the
    /// ports to camera, selection and screen. Built by the composition root (<c>MatchHudInstaller</c>); presenters only read it.
    /// </summary>
    public sealed class HudContext
    {
        /// <summary>Builds a context; <paramref name="world"/>, <paramref name="theme"/> and <paramref name="scale"/> are required.</summary>
        public HudContext(IHudWorld world, HudTheme theme, HudScaler scale, ICommandSink commands, ICameraPort camera, ISelectionPort selection,
            IScreenFilter screen, UiPointerGate gate, SurfaceBaker surfaces, HudAtlas atlas, IHudKeys keys = null)
        {
            World = world ?? throw new System.ArgumentNullException(nameof(world));
            Theme = theme;
            Scale = scale;
            Commands = commands;
            Camera = camera;
            Selection = selection;
            Screen = screen;
            Gate = gate;
            Surfaces = surfaces;
            Atlas = atlas;
            Keys = keys;
        }

        /// <summary>The HUD's keys this frame (null: none, as in tests).</summary>
        public IHudKeys Keys { get; }

        /// <summary>The match, read-only.</summary>
        public IHudWorld World { get; }

        /// <summary>The look (sprites, filter, scale rule, effects).</summary>
        public HudTheme Theme { get; }

        /// <summary>Virtual 640 × 480 units to screen pixels.</summary>
        public HudScaler Scale { get; }

        /// <summary>Where presses become game commands (null in a viewer without a match).</summary>
        public ICommandSink Commands { get; }

        /// <summary>Camera moves.</summary>
        public ICameraPort Camera { get; }

        /// <summary>Selection by type.</summary>
        public ISelectionPort Selection { get; }

        /// <summary>On-screen test for the commandee toggle.</summary>
        public IScreenFilter Screen { get; }

        /// <summary>"Pointer over the HUD" for the input controllers.</summary>
        public UiPointerGate Gate { get; }

        /// <summary>Bakes surfaces of many pieces into one texture (plan F13 D20 (1)), in the theme's look.</summary>
        public SurfaceBaker Surfaces { get; }

        /// <summary>Every HUD sprite of the theme in one texture (plan F13 D20 (2)).</summary>
        public HudAtlas Atlas { get; }

        /// <summary>The match's tribe colours (plan F19.4.5; set by <see cref="HudRoot"/>), or null: the classic colours by tribe.</summary>
        public Populous.Data.Appearance.TribePalette Tribes { get; set; }

        /// <summary>The interface's sounds (plan F14.6); silent until the composition root sets them.</summary>
        public Populous.UI.Audio.IUiSound Sounds { get; set; } = Populous.UI.Audio.UiSoundPort.Silent;
    }
}
