using Populous.Core.Spatial;
using Populous.Presentation.Cameras;
using Populous.Presentation.Looks;
using Populous.Presentation.People;
using Populous.Simulation.Session;
using UnityEngine;

namespace Populous.App.Viewer
{
    /// <summary>
    /// The viewer's debug panel (plan F4; IMGUI, a development tool): status, the match line, people and models toggles,
    /// replays, camera and picked cell, the look and camera switches and the level list. Hidden by default and toggled with F4,
    /// so a normal frame pays nothing for it; the picked line is only rebuilt while it shows.
    /// </summary>
    internal sealed class ViewerDebugPanel
    {
        /// <summary>How many braves the stress button adds at most (plan F5.6 step 5).</summary>
        public const int StressPeople = 2000;

        private static readonly string[] LookNames = { "Classic", "Software 1998" };
        private static readonly string[] DensityNames = { "8", "16", "32", "64", "128", "256" };
        private static readonly string[] SourceNames = { "CPU image", "GPU per pixel" };
        private static readonly string[] FilterNames = { "Point", "Per cell", "Smooth" };
        private static readonly string[] SeaMotionNames = { "Stepped (original)", "Smooth" };
        private static readonly string[] ZoomNames = { "Presets (original)", "Distance" };
        private static readonly string[] PeopleSizingNames = { "On screen (original)", "World" };
        private static readonly string[] ViewNames = { "640 × 480 (original)", "By screen (1.5)" };
        private static readonly string[] TribeNames = { "1", "2", "3", "4", "5", "6", "7", "8" };
        private static readonly string[] ShapeNames = { "Continent", "Islands", "Mountains" };
        private static readonly string[] SizeNames = { "128", "256" };
        private static readonly Populous.Core.Spatial.MapSize[] Sizes = { Populous.Core.Spatial.MapSize.Medium, Populous.Core.Spatial.MapSize.Large };

        private readonly IViewerPanelHost _host;
        private Vector2 _scroll;
        private ViewPresetTable _presetsByScreen;
        private string _picked = string.Empty;
        private CellCoord _pickedShown = new CellCoord(-1, -1);
        private bool _pickedHitShown;
        private int _pickedHeightShown;
        private WorldCoord _pickedPositionShown;
        private int _skirmishShape;
        private int _skirmishSize = 1;
        private int _skirmishTribes = 4;
        private int _mapType;
        private int _lookTribe;

        /// <summary>Shows <paramref name="host"/>'s scene.</summary>
        public ViewerDebugPanel(IViewerPanelHost host)
        {
            _host = host ?? throw new System.ArgumentNullException(nameof(host));
        }

        /// <summary>True while the panel shows.</summary>
        public bool Visible { get; set; }

        /// <summary>The status line (the level built, a benchmark, …).</summary>
        public string Status { get; set; } = string.Empty;

        /// <summary>A small ball shows where the picked point is drawn (a development aid).</summary>
        public bool ShowPickMarker { get; private set; }

        /// <summary>Shows or hides the panel (F4).</summary>
        public void Toggle()
        {
            Visible = !Visible;
            _pickedShown = new CellCoord(-1, -1); // rebuild the picked line on the next frame
        }

        /// <summary>The panel, in GUI coordinates (y down); empty while hidden.</summary>
        public Rect Area => !Visible ? Rect.zero
            : new Rect(_host.ConsoleOpen ? Screen.width - 290 : _host.HudRight + 10, 10, 280, Screen.height - 20);

        /// <summary>True when <paramref name="position"/> (screen pixels, origin bottom-left) is over the panel.</summary>
        public bool Contains(Vector2 position) => Area.Contains(new Vector2(position.x, Screen.height - position.y));

        /// <summary>The cell under the mouse this frame; its line is built only while the panel shows and when it changed.</summary>
        public void ShowPick(bool hit, CellCoord cell, int height, WorldCoord position)
        {
            if (!Visible || (hit == _pickedHitShown && cell.X == _pickedShown.X && cell.Z == _pickedShown.Z && height == _pickedHeightShown
                    && position.UnitsX == _pickedPositionShown.UnitsX && position.UnitsZ == _pickedPositionShown.UnitsZ))
            {
                return;
            }

            _pickedHitShown = hit;
            _pickedShown = cell;
            _pickedHeightShown = height;
            _pickedPositionShown = position;
            _picked = hit
                ? "Mouse: cell " + cell.X + ", " + cell.Z + "  height " + height + "  at " + position.UnitsX + ", " + position.UnitsZ
                : "Mouse: (no terrain)";
        }

        /// <summary>Draws the panel (from OnGUI) when it shows.</summary>
        public void Draw()
        {
            if (!Visible)
            {
                return;
            }

            GUILayout.BeginArea(Area, GUI.skin.box);
            GUILayout.Label(Status);
            GUILayout.Label(MatchLine());
            PeopleViews people = _host.People;
            if (people != null)
            {
                GUILayout.Label(people.StatusLine());
                if (people.IsAvailable)
                {
                    GUILayout.Label("People size");
                    people.Sizing = (PersonSizing)GUILayout.Toolbar((int)people.Sizing, PeopleSizingNames);
                    GUILayout.BeginHorizontal();
                    people.Visible = GUILayout.Toggle(people.Visible, "Draw people");
                    if (_host.Level != null && GUILayout.Button("Stress: up to +" + StressPeople + " braves"))
                    {
                        _host.LoadStress();
                    }

                    GUILayout.EndHorizontal();
                }
            }

            ModelViews models = _host.Models;
            if (models != null)
            {
                GUILayout.Label(models.StatusLine());
                if (models.IsAvailable)
                {
                    GUILayout.BeginHorizontal();
                    models.Visible = GUILayout.Toggle(models.Visible, "Draw models");
                    models.Context.CullBackFaces = GUILayout.Toggle(models.Context.CullBackFaces, "Cull back faces");
                    ShowPickMarker = GUILayout.Toggle(ShowPickMarker, "Show picked point");
                    GUILayout.EndHorizontal();
                }
            }

            SpectatorControls();
            _host.Replays?.DrawControls();
            PlanetCamera planet = _host.Camera;
            PlanetCameraState state = planet.State;
            ViewPreset view = planet.View;
            GUILayout.Label("Camera: cell " + (state.FocusX >> 9) + ", " + (state.FocusZ >> 9) + "  heading " + state.Heading
                + "  zoom " + state.ZoomLevel);
            GUILayout.Label("View: " + view.ViewCells + " cells, tilt " + view.PitchDegrees.ToString("F1") + "°, fov "
                + _host.ViewCamera.fieldOfView.ToString("F1") + "°, K " + view.CurvatureK + ", eye " + view.EyeDistanceCells.ToString("F1")
                + (planet.ScreenMode >= 0 ? ", mode " + planet.ScreenMode : string.Empty));
            GUILayout.Label(_picked);
            string player = _host.PlayerLine;
            if (player != null)
            {
                GUILayout.Label(player);
            }

            _host.PlayerSettings.KeepSelectionAfterOrder = GUILayout.Toggle(_host.PlayerSettings.KeepSelectionAfterOrder,
                "Stay Selected (Alt flips it for one order)");
            LookControls();
            CameraControls();
            _scroll = GUILayout.BeginScrollView(_scroll);
            for (int i = 0; i < _host.Levels.Count; i++)
            {
                if (GUILayout.Toggle(i == _host.Selected, _host.Levels[i], GUI.skin.button) && i != _host.Selected)
                {
                    _host.Load(i);
                }
            }

            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        // F15.12 spectator mode: the selected level or a generated skirmish map with every tribe played by the AI, and the
        // AI inspector's switch.
        private void SpectatorControls()
        {
            if (!_host.CanSpectate)
            {
                return;
            }

            GUILayout.Label(_host.Spectating ? "AI spectator: watching (F12 next tribe)" : "AI spectator");
            GUILayout.BeginHorizontal();
            if (_host.Selected >= 0 && GUILayout.Button("This level, all AI"))
            {
                _host.Spectate();
            }

            _host.InspectorVisible = GUILayout.Toggle(_host.InspectorVisible, "AI inspector");
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            _skirmishShape = GUILayout.Toolbar(_skirmishShape, ShapeNames);
            _skirmishSize = GUILayout.Toolbar(_skirmishSize, SizeNames, GUILayout.Width(80f));
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("Tribes " + _skirmishTribes, GUILayout.Width(60f));
            _skirmishTribes = Mathf.RoundToInt(GUILayout.HorizontalSlider(_skirmishTribes, 2f, 8f));
            if (GUILayout.Button("Skirmish", GUILayout.Width(70f)))
            {
                _host.LoadSkirmish((Populous.AI.Bench.SkirmishShape)_skirmishShape, Sizes[_skirmishSize], _skirmishTribes);
            }

            GUILayout.EndHorizontal();
            ProceduralControls();
            TribeLookControls(_host.LookOverrides, _host.ColourIds);
        }

        // F19.6: a procedural map of the chosen type, size and tribes above, every tribe with the AI.
        private void ProceduralControls()
        {
            System.Collections.Generic.IReadOnlyList<string> types = _host.MapTypeIds;
            if (types.Count == 0)
            {
                return;
            }

            _mapType = Mathf.Clamp(_mapType, 0, types.Count - 1);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("<", GUILayout.Width(24f)))
            {
                _mapType = (_mapType + types.Count - 1) % types.Count;
            }

            GUILayout.Label(types[_mapType], GUILayout.Width(90f));
            if (GUILayout.Button(">", GUILayout.Width(24f)))
            {
                _mapType = (_mapType + 1) % types.Count;
            }

            if (GUILayout.Button("Procedural", GUILayout.Width(90f)))
            {
                _host.LoadProcedural(types[_mapType], Sizes[_skirmishSize], _skirmishTribes);
            }

            GUILayout.EndHorizontal();
        }

        // F19.4.5: one tribe's colour, shaman design and building style for the next level or skirmish loaded ("level" = the
        // level's own); two tribes in play with one colour fall back to the classic looks (logged).
        private void TribeLookControls(Populous.Data.Looks.TribeLookOverride[] overrides, System.Collections.Generic.IReadOnlyList<string> colours)
        {
            if (overrides == null || colours == null || colours.Count == 0)
            {
                return;
            }

            GUILayout.Label("Tribe looks (next level or skirmish)");
            _lookTribe = GUILayout.Toolbar(_lookTribe, TribeNames);
            Populous.Data.Looks.TribeLookOverride now = overrides[_lookTribe];
            int colour = now?.ColourId != null ? IndexOf(colours, now.ColourId) + 1 : 0;
            int shaman = now?.ShamanDesign ?? 0;
            int style = now?.BuildingStyle ?? 0;
            colour = Stepper("Colour", colour, colours.Count, colour == 0 ? "level" : colours[colour - 1]);
            shaman = Stepper("Shaman", shaman, Populous.Data.Looks.TribeLook.ShamanDesigns, null);
            style = Stepper("Style", style, Populous.Data.Looks.TribeLook.BuildingStyles, null);
            var chosen = colour == 0 ? null : colours[colour - 1];
            int? design = shaman == 0 ? (int?)null : shaman;
            int? building = style == 0 ? (int?)null : style;
            var next = new Populous.Data.Looks.TribeLookOverride(chosen, design, building);
            overrides[_lookTribe] = next.IsEmpty ? null : next;
            if (GUILayout.Button("Reset every tribe's look"))
            {
                System.Array.Clear(overrides, 0, overrides.Length);
            }
        }

        // A value 0 (the level's) … max stepped with two buttons.
        private static int Stepper(string label, int value, int max, string shown)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(50f));
            if (GUILayout.Button("<", GUILayout.Width(24f)))
            {
                value = value <= 0 ? max : value - 1;
            }

            GUILayout.Label(shown ?? (value == 0 ? "level" : value.ToString(System.Globalization.CultureInfo.InvariantCulture)), GUILayout.Width(70f));
            if (GUILayout.Button(">", GUILayout.Width(24f)))
            {
                value = value >= max ? 0 : value + 1;
            }

            GUILayout.EndHorizontal();
            return value;
        }

        private static int IndexOf(System.Collections.Generic.IReadOnlyList<string> list, string id)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] == id)
                {
                    return i;
                }
            }

            return -1;
        }

        // Tick, speed and pace of the running match (the debug overlay of F4.8 shows more).
        private string MatchLine()
        {
            MatchSession session = _host.Runner != null ? _host.Runner.Session : null;
            if (session == null)
            {
                return "Match: none (no baked definitions)";
            }

            Populous.App.Matches.MatchRunStats stats = _host.Runner.Stats;
            long landChanged = _host.LastLandChangeTick;
            return "Tick " + session.Match.View.Tick + "  " + (session.IsPaused ? "paused" : session.Speed.ToString())
                + "  " + stats.TicksPerSecond + " ticks/s  " + stats.FramesPerSecond + " fps  seed " + _host.Seed
                + (landChanged >= 0 ? "\nLand changed at tick " + landChanged : string.Empty)
                + "\nP pause · N step · Shift + = / − speed · R / F raise / lower · M walk"
                + "\nLeft click select / move · drag box · right click deselect"
                + "\nSpells: click a button, then the map (Ctrl stays) · right click / Esc cancel · right click a button: charging (Shift all, Ctrl only)";
        }

        // F3.18: the look, its texture density and its filter, switched live (the level is rebuilt, the camera stays where it is).
        private void LookControls()
        {
            TerrainLook look = _host.Look;
            // The look is told apart by its sky, which the density and filter buttons never change.
            int lookIndex = look != null && look.Sky == SkyStyle.Palette ? 1 : 0;
            int densityIndex = look != null ? System.Array.IndexOf(TerrainLook.SupportedTexelsPerCell, look.TexelsPerCell) : 1;
            GUILayout.Label("Look");
            int newLook = GUILayout.Toolbar(lookIndex, LookNames);
            GUILayout.Label("Texels per cell");
            int newDensity = GUILayout.Toolbar(densityIndex, DensityNames);
            int sourceIndex = look != null ? (int)look.TexelSource : 0;
            GUILayout.Label("Texture source");
            int newSource = GUILayout.Toolbar(sourceIndex, SourceNames);
            int filterIndex = look != null ? (int)look.Filter : 0;
            GUILayout.Label("Filter");
            int newFilter = GUILayout.Toolbar(filterIndex, FilterNames);
            int seaIndex = look != null ? (int)look.SeaMotion : 1;
            GUILayout.Label("Sea swell");
            int newSea = GUILayout.Toolbar(seaIndex, SeaMotionNames);
            if (newLook != lookIndex)
            {
                _host.SwitchLook(newLook == 0 ? TerrainLook.CreateClassic() : TerrainLook.CreateSoftware1998());
            }
            else if (newDensity != densityIndex && newDensity >= 0 && look != null)
            {
                _host.SwitchLook(look.WithTexelsPerCell(TerrainLook.SupportedTexelsPerCell[newDensity]));
            }
            else if (newSource != sourceIndex && look != null)
            {
                _host.SwitchLook(look.WithTexelSource((TexelSource)newSource));
            }
            else if (newFilter != filterIndex && look != null)
            {
                _host.SwitchLook(look.WithFilter((TerrainFilter)newFilter));
            }
            else if (newSea != seaIndex && look != null)
            {
                // F4.11: only the swell's motion changes; the pace (12 steps per second) is the same.
                _host.SwitchLook(look.WithSeaMotion((SeaMotion)newSea));
            }
        }

        // F3.20 – F3.21: the zoom style and the view (the original's 640 × 480 one or the 1.5's mode of the screen), live.
        private void CameraControls()
        {
            PlanetCamera planet = _host.Camera;
            PlanetCameraSettings settings = planet.Settings;
            if (settings.PresetsByScreen != null)
            {
                _presetsByScreen = settings.PresetsByScreen;
            }

            GUILayout.Label("Zoom");
            settings.ZoomStyle = (ZoomStyle)GUILayout.Toolbar((int)settings.ZoomStyle, ZoomNames);
            if (settings.ZoomStyle == ZoomStyle.Distance && GUILayout.Button("Reset tilt (Page Up / Page Down)"))
            {
                PlanetCameraState state = planet.State;
                state.TiltSteps = settings.Normal.TiltSteps;
                state.TiltSpeed = 0f;
                planet.SetState(state);
            }

            if (_presetsByScreen != null)
            {
                GUILayout.Label("View");
                int view = settings.PresetsByScreen != null ? 1 : 0;
                settings.PresetsByScreen = GUILayout.Toolbar(view, ViewNames) == 1 ? _presetsByScreen : null;
            }
        }
    }
}
