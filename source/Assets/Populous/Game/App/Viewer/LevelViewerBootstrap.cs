using System.Collections.Generic;
using System.Diagnostics;
using Populous.App.Content;
using Populous.App.Diagnostics;
using Populous.App.Matches;
using Populous.App.Original;
using Populous.Core.Diagnostics;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Content;
using Populous.Data.Definitions;
using Populous.Data.Levels;
using Populous.Data.Timing;
using Populous.DevConsole.Entities;
using Populous.DevConsole.Selection;
using Populous.DevConsole.Simulation;
using Populous.Input.Cameras;
using Populous.Input.Controls;
using Populous.Input.Orders;
using Populous.Input.Players;
using Populous.Presentation.Appearance;
using Populous.Presentation.Cameras;
using Populous.Presentation.Entities;
using Populous.Presentation.Models;
using Populous.Presentation.People;
using Populous.Presentation.Looks;
using Populous.Presentation.Planet;
using Populous.Presentation.Selection;
using Populous.Presentation.Terrain;
using Populous.Presentation.Worlds;
using Populous.Simulation.Commands;
using Populous.Simulation.Commands.Debug;
using Populous.Simulation.Commands.Session;
using Populous.Simulation.Diagnostics;
using Populous.Simulation.Matches;
using Populous.Simulation.Selection;
using Populous.Simulation.Session;
using Populous.Simulation.Terrain;
using Populous.UI.Debug;
using UnityEngine;
using UnityEngine.InputSystem;
using Debug = UnityEngine.Debug;

namespace Populous.App.Viewer
{
    /// <summary>
    /// Development scene (plan F3.5 – F3.12): pick any baked level, build its <see cref="MapGrid"/> and show it as the
    /// original does: the wrapped, curved terrain (<see cref="TerrainView"/>), the world's sky (<see cref="SkyView"/>)
    /// and the original's camera (<see cref="PlanetCamera"/>: arrows, Ctrl + arrows, = and −, mouse at the edges).
    /// Logs how long the terrain takes to build. The level list is IMGUI: a development tool.
    /// Since F4.3 the level runs as a match (<see cref="MatchRunner"/>): P pauses, N steps one tick, Shift + = / −
    /// change the game speed as the original (since F6.1, through the control map; = and − alone zoom); since F4.4 they are commands, and R / F raise / lower the land
    /// of the cell under the mouse (a cheat command; the mesh follows through the TerrainChanged event). Since F4.7 a
    /// match can be recorded (Record restarts the level, Stop saves the replay) and the last replay played back, with
    /// the result of its verification. Since F4.8–F4.9 the debug overlay (F3) shows the match's numbers and the
    /// console's <c>sim.*</c> commands drive the running match. Since F6.3 – F6.5 the local player plays with the mouse
    /// (<see cref="PlayerController"/>): the brackets show the person under the pointer, a click selects a follower, a drag
    /// draws the box on the ground with its beam and selects the followers inside, a click on the ground sends the selection
    /// there and a right-click deselects.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(40)] // before PlanetCamera (50): the console switches the control map off before the camera reads it
    public sealed class LevelViewerBootstrap : MonoBehaviour, IViewerPanelHost, IViewerSaveHost
    {
        [SerializeField, Tooltip("Shader of the terrain (Populous/Terrain).")]
        private Shader _terrainShader;

        [SerializeField, Tooltip("Shader of the sky (Populous/Sky).")]
        private Shader _skyShader;

        [SerializeField, Tooltip("Shader of the hardware sky's backdrop (Populous/SkyLayers).")]
        private Shader _skyLayersShader;

        [SerializeField, Tooltip("Shader of the hardware sky's clouds (Populous/SkyClouds).")]
        private Shader _skyCloudsShader;

        [SerializeField, Tooltip("Catalog that resolves the level's world id; optional until the worlds are imported.")]
        private WorldCatalog _worlds;

        [SerializeField, Tooltip("How the planet is drawn; empty = Classic (the hardware renderer's look).")]
        private TerrainLook _look;

        [SerializeField, Tooltip("Optional: created when empty.")]
        private Camera _camera;

        [SerializeField, Tooltip("Optional: created when empty.")]
        private TerrainView _terrain;

        [SerializeField, Tooltip("Optional: created when empty.")]
        private SkyView _sky;

        [SerializeField, Tooltip("Optional: created when empty.")]
        private PlanetCamera _planetCamera;
        private Populous.App.Matches.MatchCameraKeys _cameraKeys; // key map PR D2: camera points, following, H, alarm, numpad 0
        private InputAction[] _setPointKeys;
        private System.Action _deselectAll;
        private Populous.App.Matches.PanelKeys _panelKeys; // key map PR D3: the 1.5's spell / building / select-by-type actions
        private InputAction[] _goToPointKeys;

        [SerializeField, Tooltip("Shader of the scenery sprites (Populous/EntitySprite).")]
        private Shader _entitySpriteShader;

        [SerializeField, Tooltip("Shader of people, drawn as one batch a sheet (Populous/EntitySpriteBatch).")]
        private Shader _entitySpriteBatchShader;

        [SerializeField, Tooltip("Shader of scenery and buildings (Populous/EntityModel).")]
        private Shader _entityModelShader;

        [SerializeField, Tooltip("Darkening with camera depth of the terrain and the models, and the sea's far highlights.")]
        private DistanceShadeStyle _distanceShade = new DistanceShadeStyle();

        [SerializeField, Tooltip("Path → art table generated by Populous > Import > People; loaded from its folder in the editor when empty.")]
        private BuiltInAppearanceAssets _appearanceAssets;

        [SerializeField, Tooltip("Clip key → audio table generated by Populous > Import original content > Import audio; loaded from its folder in the editor when empty.")]
        private Populous.Audio.Clips.BuiltInAudioClips _audioClips;

        [SerializeField, Tooltip("Shader of the screen overlay (Populous/ScreenOverlay): the hover brackets.")]
        private Shader _screenOverlayShader;

        [SerializeField, Tooltip("Shader of the selection box's floor (Populous/GroundOverlay).")]
        private Shader _groundOverlayShader;

        [SerializeField, Tooltip("Shader of the plan outlines (Populous/PlanOutline).")]
        private Shader _planOutlineShader;

        [SerializeField, Tooltip("Shader of the beam over the selection box (Populous/SelectionBeam).")]
        private Shader _selectionBeamShader;

        [SerializeField, Tooltip("Shader of the hover outline of buildings and scenery (Populous/ModelOutline).")]
        private Shader _modelOutlineShader;

        [SerializeField, Tooltip("Shader of the effect sprites and chimney smoke (Populous/EffectParticle).")]
        private Shader _effectParticleShader;

        [SerializeField, Tooltip("How selection feedback looks; empty = the original's defaults.")]
        private SelectionStyle _selectionStyle;

        [SerializeField] private string _firstLevel = "campaign-01";

        [SerializeField, Tooltip("The game's match scene (F13.10): plays GameFlow's level, hides the debug panel, leaves to the main menu.")]
        private bool _gameMode;

        private const float PickDistanceCells = 200f;

        private IReadOnlyList<string> _levels = new string[0];
        private int _selected = -1;
        private System.Action _restart; // plays the match on screen again from the start ("Restart level"): set by each loader
        private bool _ownsMaterials;
        private bool _ownsLook;
        private TerrainPicker _picker;

        // The viewer's debug panel (IMGUI): hidden by default and toggled with F4.
        private ViewerDebugPanel _panel;

        // Profiler markers of the view systems, shown in the Profiler's CPU timeline.
        private static readonly Unity.Profiling.ProfilerMarker ModelsMarker = new Unity.Profiling.ProfilerMarker("Populous.Views.Models");
        private static readonly Unity.Profiling.ProfilerMarker FacesMarker = new Unity.Profiling.ProfilerMarker("Populous.Views.FlyingFaces");
        private static readonly Unity.Profiling.ProfilerMarker HuntersMarker = new Unity.Profiling.ProfilerMarker("Populous.Views.HunterBodies");
        private static readonly Unity.Profiling.ProfilerMarker EffectsMarker = new Unity.Profiling.ProfilerMarker("Populous.Views.Effects");
        private static readonly Unity.Profiling.ProfilerMarker ChimneysMarker = new Unity.Profiling.ProfilerMarker("Populous.Views.Chimneys");
        private static readonly Unity.Profiling.ProfilerMarker PeopleMarker = new Unity.Profiling.ProfilerMarker("Populous.Views.People");
        private Transform _marker;

        private readonly ILog _log = new UnityLog(LogLevel.Info);
        private readonly TribeRamps _tribeRamps = new TribeRamps();
        private Populous.Data.Appearance.TribePalette _tribePalette;
        private MatchSetupBuilder _setup; // definitions, AI content, looks and the matches built from them
        private Populous.AI.AiExtension _aiExtension; // of _aiMatch (F15.12: the ai.* console commands)
        private Match _aiMatch;
        private MatchRunner _runner;
        private ulong _seed;
        private CommandSink _sink;

        // F15.12 spectator mode: every tribe plays with the AI; the local player only watches (session and selection commands).
        private ICommandSink _playerSink; // the local player's input: _sink, or a SpectatorCommandSink while spectating
        private bool _spectating;
        private Populous.App.Spectating.SpectatorSession _spectator; // F19.7: the auto-director while an all-AI match is watched
        private Populous.Data.Spectator.SpectatorCatalog _spectatorCatalog;
        private Populous.App.Spectating.AiIntentView _spectatorPlans; // F19.7 PR D: the AI's plans, read only (none without AI)
        private bool _spectatorBubbles; // F19.7 P10: the AI plan bubbles are on (key I; off by default, Q9 b)
        private MatchTally _tally; // the level status panel's counters (key S and the end screen)
        private LevelStatusSource _levelStatus;
        private bool _levelStatusOn;
        private bool _spectatorStats; // F19.7 P14: the stats screen is open (Tab)
        private ViewerAiInspector _inspector;
        private TerrainEventListener _terrainEvents;
        private bool _hasPick;
        private CellCoord _pickedCell;
        private const int RaiseAmount = 64;
        private static readonly CommandOrigin ViewerOrigin = new CommandOrigin(Populous.Core.Identity.TribeId.FromRaw(1), CommandSource.Human);
        private LevelDefinition _level;
        private ViewerReplays _replays;
        private ViewerSaves _saves; // F17.3: save and load (screens, quick keys, autosave, console save.*)
        private ViewerSaveController _saveTiming; // F17.3: autosaves, quick keys and the save screenshot
        private System.Collections.Generic.IReadOnlyList<Populous.Data.Skirmish.AiSeat> _aiSeats; // of the match on screen, null = the level's
        private SimDebugOverlay _overlay;
        private readonly MatchConsoles _consoles = new MatchConsoles();
        private ViewerBenchmark _benchmark;

        // F9.6: the temporary build mode (D17) and its preview (D18).
        private Populous.Input.Buildings.BuildModeController _buildMode;
        private Populous.Presentation.Buildings.PlanOutlineView _preview;
        private Material _planOutlineMaterial;
        private Populous.Presentation.Guard.GuardPostView _guardPosts;
        private Populous.Presentation.Guard.GuardPostMarkers _guardMarkers;
        private readonly GuardPostAnchorPort _guardPostAnchors = new GuardPostAnchorPort();
        private Populous.Input.Buildings.BuildModeInput _buildInput;
        private SelectionConsoleCommands _selectionConsole;
        private readonly Populous.DevConsole.ConsoleTribe _consoleTribe = new Populous.DevConsole.ConsoleTribe(TribeId.FromRaw(1)); // the tribe the console acts for
        private PeopleViews _people;
        private ControlsHost _controls;
        private ModelViews _models;

        // F6.3 – F6.5: the local player's pointer.
        private readonly PlayerSettings _playerSettings = new PlayerSettings();
        private LocalPlayer _localPlayer;
        private PlayerController _controller;
        private ViewerPointerTargets _targets;
        private ViewerGroupCamera _groupCamera;
        private InputAction[] _groupKeys;
        private GroupNumberTimers _groupNumbers;
        private OrderQueueMarker _queueMarker;
        private OrderMarkerView _markers;
        private SelectionOverlay _selectionOverlay;
        private Populous.UI.Info.ThingInfoPresenter _info;
        private Populous.UI.Tooltips.WorldTooltipTexts _worldTips;
        private string _worldTipsLanguage; // the language _worldTips was read in (the HUD's, which follows the options)
        private Populous.Presentation.Buildings.ChimneySmokeView _chimneys;
        private Populous.Presentation.Buildings.FlyingFacesView _faces;
        private Populous.Presentation.Buildings.SinkingWrecksView _wrecks;
        private Populous.Presentation.Buildings.VehicleScaffoldsView _scaffolds;
        private Populous.Presentation.Models.HunterBodiesView _hunterBodies;
        private Populous.Presentation.Effects.EffectViewSystem _effectViews;
        private Populous.Presentation.Effects.EffectCueCatalogue _cueCatalogue;
        private Populous.Presentation.Effects.EffectSpriteSet _effectSprites;

        // T1: the spell panel, cast mode, its pointer and the range ring.
        private Populous.Input.Spells.SpellModeController _spellMode;

        // F13.1: the in-game HUD (side panel at the left; the 3D view starts right of it).
        private MatchHudInstaller _hud;
        private PlanetCameraPort _cameraPort;
        private WorldViewMode _worldView;
        private Populous.Presentation.WorldView.WorldViewStyle _planetStyle;
        private readonly LevelIntro _intro = new LevelIntro();
        private bool _introGlobe;
        private Vector2 _introTarget;
        private bool _introPending;
        private IPlanetCameraInputSource _cameraInputBeforeWorldView;
        private int _worldViewLeftFrame = -1;
        private Populous.Presentation.Spells.SpellCursorView _spellCursor;
        private Populous.Presentation.Spells.SpellRangeRingView _ring;
        private Populous.Presentation.Spells.SpellTargetCellView _targetCell;
        private Populous.Input.Spells.SpellModeInput _spellInput;

        [SerializeField, Tooltip("How info popups look and live (the original's and the 1.5's values by default).")]
        private Populous.UI.Info.ThingInfoStyle _infoStyle = new Populous.UI.Info.ThingInfoStyle();

        [SerializeField, Tooltip("How chimney smoke behaves (the original's values by default).")]
        private Populous.Presentation.Buildings.ChimneySmokeRules _chimneyRules = new Populous.Presentation.Buildings.ChimneySmokeRules();
        private SelectionBeamView _beam;
        private GroundBoxView _boxView;
        private ModelOutlineView _outline;
        private GameCursorView _cursor;
        private int _cursorSize = CursorSize.Automatic;
        private bool _cursorHidden;
        private int _clicksSeen;
        private readonly Vector2[] _beamOutline = new Vector2[SelectionBeamView.MaxEnds];
        private Material _overlayMaterial;
        private Material _groundOverlayMaterial;
        private Material _beamMaterial;
        private bool _ownsSelectionStyle;
        private CameraFrame _frame;
        private bool _hasFrame;
        private Populous.Core.Identity.EntityId _hoverUnit;

        private void Awake()
        {
            _setup = new MatchSetupBuilder(_log);
            _panel = new ViewerDebugPanel(this);
            _inspector = new ViewerAiInspector(gameObject, MatchSetupBuilder.ReadAiInspector(), ObserveTribe, () => _aiOverlay, () => _hud?.Text);
            if (_camera == null)
            {
                var cameraObject = new GameObject("Viewer camera");
                _camera = cameraObject.AddComponent<Camera>();
                _camera.clearFlags = CameraClearFlags.SolidColor;
                _camera.backgroundColor = new Color(0.08f, 0.08f, 0.1f);
                _camera.nearClipPlane = 0.3f;
                _camera.farClipPlane = 1000f;
            }

            if (_terrain == null)
            {
                _terrain = new GameObject("Terrain").AddComponent<TerrainView>();
            }

            if (_sky == null)
            {
                _sky = new GameObject("Sky").AddComponent<SkyView>();
            }

            if (_planetCamera == null)
            {
                _planetCamera = _camera.gameObject.AddComponent<PlanetCamera>();
            }

            // F6.1: every key and the mouse come through the control map.
            _controls = new ControlsHost();
            _planetCamera.InputSource = new PanelWheelGate(new CameraInputReader(_controls), p => _inspector.Contains(p));

            _runner = gameObject.GetComponent<MatchRunner>();
            if (_runner == null)
            {
                _runner = gameObject.AddComponent<MatchRunner>();
            }

            _terrainEvents = new TerrainEventListener(_terrain);
            _runner.AddListener(_terrainEvents);
            CreatePeopleViews();
            CreateSelectionViews();
            _overlay = gameObject.AddComponent<SimDebugOverlay>();
            _overlay.Bind(_runner);

            if (_look == null)
            {
                _look = TerrainLook.CreateClassic();
                _ownsLook = true;
            }

            _terrain.Look = _look;
            _sky.Look = _look;

            if (_sky.Material == null)
            {
                _sky.Material = new Material(_skyShader != null ? _skyShader : Shader.Find("Populous/Sky"));
                _sky.LayersMaterial = new Material(_skyLayersShader != null ? _skyLayersShader : Shader.Find("Populous/SkyLayers"));
                _sky.CloudsMaterial = new Material(_skyCloudsShader != null ? _skyCloudsShader : Shader.Find("Populous/SkyClouds"));
                _ownsMaterials = true;
            }

            if (_terrain.Material == null)
            {
                _terrain.Material = new Material(_terrainShader != null ? _terrainShader : Shader.Find("Populous/Terrain"));
                _ownsMaterials = true;
            }
        }

        private void OnValidate() => DistanceShade.Apply(_distanceShade);

        // True while a replay plays: the viewer's own commands (keys, clicks, casts) are off.
        private bool ReplayPlaying => _replays != null && _replays.IsPlaying;

        GameDefinitions IViewerHost.Definitions => _setup.Definitions;

        LevelDefinition IViewerHost.Level => _level;

        bool IViewerHost.Spectating => _spectating;

        MatchRunner IViewerHost.Runner => _runner;

        CommandSink IViewerHost.Sink => _sink;

        PlanetCamera IViewerHost.Camera => _planetCamera;

        PeopleViews IViewerHost.People => _people;

        GameDefinitions IViewerSaveHost.Definitions => _setup.Definitions;

        Populous.AI.AiSetup IViewerSaveHost.AiSetup => _setup.AiSetup;

        LevelDefinition IViewerSaveHost.Level => _level;

        MatchRunner IViewerSaveHost.Runner => _runner;

        PlanetCamera IViewerSaveHost.Camera => _planetCamera;

        byte[] IViewerSaveHost.Screenshot => _saveTiming?.Screenshot;

        Populous.Data.Saving.SaveMode IViewerSaveHost.SaveMode =>
            _runner != null && _runner.Match?.Setup.Skirmish != null ? Populous.Data.Saving.SaveMode.Skirmish : Populous.Data.Saving.SaveMode.Level;

        int IViewerSaveHost.LocalTribe => _localPlayer.Tribe.Raw;

        bool IViewerSaveHost.Spectating => _spectating;

        System.Collections.Generic.IReadOnlyList<Populous.Data.Skirmish.AiSeat> IViewerSaveHost.AiSeats => _aiSeats;

        Populous.Simulation.Replays.ReplayRecorder IViewerSaveHost.Recorder => _replays?.Recorder;

        MatchMessages IViewerSaveHost.Messages => _hud?.Messages;

        Populous.UI.Hud.Panel.SidePanelPresenter IViewerSaveHost.Panel => _hud?.Panel;

        // F17.3 §3.5: no save during the level intro, after the end, nor while a replay plays.
        string IViewerSaveHost.CannotSave =>
            _replays != null && _replays.IsPlaying ? "ui.save.replay"
            : _introPending || _intro.Active ? "ui.save.intro"
            : _endSequence != null && _endSequence.Result != 0 ? "ui.save.ended"
            : null;

        ILog IViewerSaveHost.Log => _log;

        ILog IViewerHost.Log => _log;

        string IViewerHost.Status
        {
            set => _panel.Status = value;
        }

        // F19.7 P15: the match again from tick 0 as it was set up (skirmish setup, or its level with the same seats, watched
        // or played), so its replay can be read back; a level not in the baked list goes inline in the replay.
        bool IViewerHost.RestartForRecording(out bool inlineLevel, out string refusal)
        {
            inlineLevel = false;
            refusal = null;
            Match current = _runner.Match;
            if (current == null || _level == null || _restart == null)
            {
                refusal = "Not recordable: this match cannot be played again from the start (a benchmark or a replay)";
                return false;
            }

            Populous.Data.Skirmish.SkirmishSetup skirmish = current.Setup.Skirmish;
            if (skirmish != null)
            {
                LoadSkirmishSetup(skirmish); // a new seed, which draws the setup's random picks again
                // A generated map goes inline too (plan F19.6 §9.1, Q11): a later generator would build another map from the
                // same setup, and the replay would no longer match its level.
                inlineLevel = skirmish.Map.Procedural != null;
            }
            else
            {
                _benchmark?.Abort();
                inlineLevel = _selected < 0 || _level.Id != _levels[_selected]; // a generated map: not readable by its id
                LevelDefinition level = _level;
                Run(NewMatch(level, _spectating && _aiSeats == null, null, _aiSeats), level, 0); // _restart stays: same setup
            }

            if (ReferenceEquals(_runner.Match, current))
            {
                refusal = "Not recording: the match was not rebuilt (" + _panel.Status + ")";
                return false;
            }

            return true;
        }

        void IViewerHost.Run(Match match, LevelDefinition level, long gridMs)
        {
            // A benchmark match: "Restart level" loads its baked level (Select set it), never the previous loader's match; nobody plays it.
            int selected = _selected;
            _restart = selected >= 0 ? () => Load(selected) : (System.Action)null;
            _spectating = false;
            _aiSeats = null;
            Run(match, level, gridMs);
        }

        void IViewerHost.RunReplay(Match match, LevelDefinition level, bool spectating)
        {
            // "Restart level" loads its baked level (Select set it). A watched replay runs the director (F19.7 P15); its AI
            // is not rebuilt (the orders are in the replay), so the AI inspector stays shut.
            int selected = _selected;
            _restart = selected >= 0 ? () => Load(selected) : (System.Action)null;
            _spectating = spectating;
            _aiSeats = null;
            Run(match, level, 0);
            if (spectating)
            {
                _inspector.Visible = false;
            }
        }

        bool IViewerHost.ShowIncidents(Populous.Data.Spectator.LeagueIncidentFile incidents)
        {
            if (_spectator == null)
            {
                return false;
            }

            _spectator.ShowIncidents(incidents); // F19.7 P16: development mode
            BindSpectatorHud();
            return true;
        }

        void IViewerHost.Select(string levelId)
        {
            int index = levelId != null ? IndexOf(levelId) : -1;
            if (levelId == null || index >= 0)
            {
                _selected = index;
            }
        }

        void IViewerHost.DropConsoles() => DropConsoles();

        IReadOnlyList<string> IViewerPanelHost.Levels => _levels;

        int IViewerPanelHost.Selected => _selected;

        void IViewerPanelHost.Load(int index) => Load(index);

        void IViewerPanelHost.LoadStress() => LoadStress();

        bool IViewerPanelHost.CanSpectate => _setup.Definitions != null && _setup.AiSetup != null;

        void IViewerPanelHost.Spectate() => LoadSpectator();

        Populous.Data.Looks.TribeLookOverride[] IViewerPanelHost.LookOverrides => _setup.LookOverrides;

        System.Collections.Generic.IReadOnlyList<string> IViewerPanelHost.ColourIds => _setup.ColourIds;

        void IViewerPanelHost.LoadSkirmish(Populous.AI.Bench.SkirmishShape shape, MapSize size, int tribes) => LoadSkirmish(shape, size, tribes);

        System.Collections.Generic.IReadOnlyList<string> IViewerPanelHost.MapTypeIds => _setup.MapTypeIds;

        void IViewerPanelHost.LoadProcedural(string typeId, MapSize size, int tribes) => LoadProcedural(typeId, size, tribes);

        bool IViewerPanelHost.InspectorVisible
        {
            get => _inspector.Visible;
            set => _inspector.Visible = value;
        }

        ModelViews IViewerPanelHost.Models => _models;

        Camera IViewerPanelHost.ViewCamera => _camera;

        ViewerReplays IViewerPanelHost.Replays => _replays;

        TerrainLook IViewerPanelHost.Look => _look;

        void IViewerPanelHost.SwitchLook(TerrainLook look) => SwitchLook(look);

        ulong IViewerPanelHost.Seed => _seed;

        long IViewerPanelHost.LastLandChangeTick => _terrainEvents != null ? _terrainEvents.LastChangeTick : -1;

        string IViewerPanelHost.PlayerLine => _localPlayer != null && _runner.Match != null
            ? "Player: tribe " + _localPlayer.Tribe.Raw + ", selected " + _runner.Match.View.Selection.CountOf(_localPlayer.Tribe)
                + (_hoverUnit.IsNone ? string.Empty : ", pointer on " + _hoverUnit)
            : null;

        PlayerSettings IViewerPanelHost.PlayerSettings => _playerSettings;

        bool IViewerPanelHost.ConsoleOpen => ConsoleOpen();

        float IViewerPanelHost.HudRight => HudPanelRight();

        private void Start()
        {
            DistanceShade.Apply(_distanceShade);
            _setup.ReadContent();
            LoadAudio();
            _replays = new ViewerReplays(this);
            _saves = new ViewerSaves(this);
            _saveTiming = new ViewerSaveController(_saves, this, () => _runner, () => ((IViewerSaveHost)this).CannotSave, Notice, _gameMode);
            _benchmark = new ViewerBenchmark(this, gameObject);
            _levels = BakedContentReader.ListLevels();
            if (_benchmark.TryStartFromCommandLine())
            {
                return;
            }

            if (_gameMode)
            {
                _panel.Visible = false;
                if (!string.IsNullOrEmpty(Flow.GameFlow.PendingLevel))
                {
                    _firstLevel = Flow.GameFlow.PendingLevel;
                }
            }

            ApplySettings();
            int first = IndexOf(_firstLevel);
            if (_gameMode && !string.IsNullOrEmpty(Flow.GameFlow.PendingSave))
            {
                string save = Flow.GameFlow.PendingSave;
                Flow.GameFlow.PendingSave = null;
                if (!LoadSave(save))
                {
                    Flow.GameFlow.LoadError = _panel.Status; // the main menu says why
                    Flow.GameFlow.ToMainMenu(); // the panel is hidden in game mode: back to the menu, not an empty match
                }
            }
            else if (_gameMode && Flow.GameFlow.PendingSkirmish != null)
            {
                LoadSkirmishSetup(Flow.GameFlow.PendingSkirmish);
            }
            else if (first >= 0)
            {
                Load(first);
            }
            else
            {
                _panel.Status = _levels.Count == 0 ? "No baked levels: run Populous > Bake content." : "Pick a level.";
            }
        }

        private int IndexOf(string id)
        {
            for (int i = 0; i < _levels.Count; i++)
            {
                if (_levels[i] == id)
                {
                    return i;
                }
            }

            return -1;
        }

        private void Load(int index)
        {
            _benchmark?.Abort();
            // Read first: if it throws, the level on screen, its match and the selection stay as they were.
            LevelDefinition level = BakedContentReader.ReadLevel(_levels[index]);
            _selected = index;
            _restart = () => Load(index);

            var watch = Stopwatch.StartNew();
            if (_setup.Definitions != null)
            {
                Run(NewMatch(level), level, watch.ElapsedMilliseconds);
                _introPending = true; // next frame, once the views have drawn the level once
                return;
            }

            _replays?.Drop();
            DropConsoles();
            _runner.Unbind();
            _people?.Unbind();
            _sink = null;
            _playerSink = null;
            DropController();
            MapGrid grid = MapGridFactory.Create(level);
            _level = level;
            if (_objectShadows != null)
            {
                _runner.RemoveListener(_objectShadows);
                _objectShadows = null;
            }

            _terrain.ObjectShadows = null;
            _terrain.Footprints = null;
            _terrain.Scorched = null;
            DropEffects();
            BindViews(level, grid, watch.ElapsedMilliseconds);
        }

        // F5.6 step 5: the level on screen with many more braves, to measure the cost of drawing people.

        private void LoadStress()
        {
            if (_setup.Definitions == null || _selected < 0)
            {
                return;
            }

            _benchmark?.Abort();
            LevelDefinition level = StressLevel.WithPeople(BakedContentReader.ReadLevel(_levels[_selected]), ViewerDebugPanel.StressPeople, 1);
            _restart = LoadStress;
            var watch = Stopwatch.StartNew();
            Run(NewMatch(level), level, watch.ElapsedMilliseconds);
        }

        // F15.12 spectator mode: the selected level again, every tribe with the AI.
        private void LoadSpectator()
        {
            if (_setup.Definitions == null || _setup.AiSetup == null || _selected < 0)
            {
                return;
            }

            _benchmark?.Abort();
            LevelDefinition level = BakedContentReader.ReadLevel(_levels[_selected]);
            _restart = LoadSpectator;
            var watch = Stopwatch.StartNew();
            Run(NewMatch(level, spectate: true), level, watch.ElapsedMilliseconds);
            _introPending = true;
        }

        // F15.12 spectator mode: a generated skirmish map (the AI bench's), every tribe with the AI.
        private void LoadSkirmish(Populous.AI.Bench.SkirmishShape shape, MapSize size, int tribes, ulong? mapSeed = null)
        {
            if (_setup.Definitions == null || _setup.AiSetup == null)
            {
                return;
            }

            _benchmark?.Abort();
            var watch = Stopwatch.StartNew();
            ulong seed = mapSeed ?? unchecked((ulong)System.DateTime.UtcNow.Ticks);
            LevelDefinition level = new Populous.AI.Bench.SkirmishMap(new Populous.AI.Bench.SkirmishMapSpec(size, shape, tribes, seed)).Level;
            _selected = -1; // a generated map is not in the baked list ("This level" would reload the previous one)
            _restart = () => LoadSkirmish(shape, size, tribes, seed); // the same map again
            Run(NewMatch(level, spectate: true), level, watch.ElapsedMilliseconds);
        }

        // F19.5.7: a skirmish from the setup screen; the match seed also draws the setup's random choices (special spell).
        private void LoadSkirmishSetup(Populous.Data.Skirmish.SkirmishSetup skirmish, ulong? matchSeed = null)
        {
            if (_setup.Definitions == null)
            {
                return;
            }

            _benchmark?.Abort();
            var watch = Stopwatch.StartNew();
            ulong seed = matchSeed ?? unchecked((ulong)System.DateTime.UtcNow.Ticks);
            Populous.Data.Skirmish.SkirmishBuild build;
            try
            {
                build = Flow.SkirmishMatches.Build(skirmish, _setup.Definitions, seed);
            }
            catch (System.Exception e) when (e is System.IO.IOException || e is ContentFormatException || e is System.ArgumentException
                || e is System.Collections.Generic.KeyNotFoundException)
            {
                _panel.Status = "Skirmish not built: " + e.Message;
                Debug.LogWarning("[LevelViewer] " + _panel.Status);
                if (_gameMode)
                {
                    Flow.GameFlow.ToMainMenu(); // the panel is hidden in game mode: back to the menu, not an empty match
                }

                return;
            }

            _selected = -1; // not in the baked list: "Restart level" builds the same setup again on the same seed
            _restart = () => LoadSkirmishSetup(skirmish, seed); // the seed also drew the setup's random picks: the same match again
            Run(NewMatch(build.Level, false, skirmish, build.AiSeats, seed), build.Level, watch.ElapsedMilliseconds, skirmish.StartSpeedMultiplier);
            _introPending = true;
        }

        // F17.3: the match of a save file, built from its setup and restored; the parts (camera, messages, speed, samples)
        // after the views are bound. A refused or broken save leaves the match on screen as it was.
        private bool LoadSave(string path)
        {
            if (_setup.Definitions == null)
            {
                _panel.Status = "no game definitions (bake the content)";
                return false; // a running benchmark goes on
            }

            _benchmark?.Abort();
            var watch = Stopwatch.StartNew();
            Match match = _setup.LoadSave(path, _saves, out Populous.Data.Saving.SaveDocument save, out Populous.AI.AiExtension ai, out string error);
            if (match == null)
            {
                _panel.Status = error;
                Debug.LogWarning("[LevelViewer] " + _panel.Status);
                return false;
            }

            _aiExtension = ai;
            _aiMatch = match;
            _aiSeats = save.Match.AiSeats;
            _spectating = save.Match.Spectating && ai != null;
            Populous.Data.Skirmish.SkirmishSetup skirmish = match.Setup.Skirmish;
            ulong seed = match.Setup.Seed;
            _selected = skirmish != null ? -1 : IndexOf(save.Level.Id);
            int selected = _selected;
            _restart = skirmish != null ? () => LoadSkirmishSetup(skirmish, seed)
                : selected >= 0 ? () => Load(selected) : (System.Action)null; // "Restart level" plays it from the start
            Run(match, save.Level, watch.ElapsedMilliseconds);
            _introPending = false; // a loaded match goes on where it was: no level intro
            _saveTiming?.SkipStartAutosave(); // nor a start autosave
            int localTribe = save.Match.LocalTribe;
            if (!_spectating && localTribe >= 1 && localTribe <= TribeId.MaxTribes)
            {
                ObserveTribe(TribeId.FromRaw(localTribe)); // the tribe the player had when saving (no-op when it is the level's)
            }

            System.Collections.Generic.IReadOnlyList<string> failed = Saving.MatchSaves.LoadParts(save, _saves.Parts());
            for (int i = 0; i < failed.Count; i++)
            {
                Debug.LogWarning("[LevelViewer] save part not restored: " + failed[i]);
            }

            if (save.Replay != null)
            {
                try
                {
                    _replays?.Resume(save.Replay);
                }
                catch (System.InvalidOperationException e)
                {
                    Debug.LogWarning("[LevelViewer] the save's replay does not go on: " + e.Message);
                }
            }

            _panel.Status = "Loaded " + System.IO.Path.GetFileName(path) + " at tick " + match.View.Tick + " (" + watch.ElapsedMilliseconds + " ms)";
            Debug.Log("[LevelViewer] " + _panel.Status);
            return true;
        }

        // F19.6: a procedural map, every tribe with the AI; the report (fairness, world) goes on the status line.
        private void LoadProcedural(string typeId, MapSize size, int tribes, ulong? mapSeed = null)
        {
            Populous.Data.Generation.MapTypeCatalog types = _setup.MapTypesOnce();
            if (_setup.Definitions == null || _setup.AiSetup == null || types == null)
            {
                return;
            }

            _benchmark?.Abort();
            var watch = Stopwatch.StartNew();
            var spec = new Populous.Data.Generation.ProceduralMapSpec.Builder
            {
                TypeId = typeId,
                Size = size,
                Tribes = tribes,
                Seed = mapSeed ?? unchecked((ulong)System.DateTime.UtcNow.Ticks),
            }.Build();
            Populous.Data.Generation.GeneratedMap map = Populous.Data.Generation.ProceduralMapGenerator.Generate(spec, types,
                Populous.Data.Generation.HeadSpell.Pool(_setup.Definitions.Spells));
            long generateMs = watch.ElapsedMilliseconds;
            _selected = -1;
            ulong specSeed = spec.Seed;
            _restart = () => LoadProcedural(typeId, size, tribes, specSeed); // the same map again
            Run(NewMatch(map.Level, spectate: true), map.Level, watch.ElapsedMilliseconds);
            _panel.Status = "Procedural " + typeId + " seed " + spec.Seed + ": fairness " + map.Report.FairnessPercent + " %, attempt "
                + map.Report.Attempt + (map.Report.Valid ? string.Empty : " (" + map.Report.Rejection + ")") + ", generated in "
                + generateMs + " ms. " + _panel.Status;
            Debug.Log("[LevelViewer] " + _panel.Status);
        }

        // F19.4.4 / F19.4.5: a match's tribe looks wherever they show: the people's and buildings' colour ramps, the shaman
        // designs, the tribes' names and UI colours, the HUD boxes and bars, the scanner, popups and tinted effects. The colours
        // are read once; without them the art keeps its own colours and the UI the classic ones.
        private void ApplyTribeLooks(Match match)
        {
            Populous.Data.Appearance.TribeColours colours = _setup.Colours;
            Populous.Data.Looks.MatchTribeLooks looks = match.Definitions.Looks;
            if (colours == null)
            {
                TribeRamps.Clear();
                _tribePalette = null;
            }
            else
            {
                _tribeRamps.Apply(looks, colours);
                _tribePalette = Populous.Data.Appearance.TribePalette.Of(looks, colours);
            }

            _people?.ApplyLooks(looks, _tribePalette);
            _hud?.Root?.SetTribes(_tribePalette);

            // The tribal names follow the level (its own names) or each tribe's shaman.
            var tribal = Populous.UI.Text.MatchTribalNames.Of(match.Setup.Level, looks);
            if (_hud?.RichContext != null)
            {
                _hud.RichContext.TribalNames = tribal;
            }

            if (_hud?.SpectatorTexts != null)
            {
                _hud.SpectatorTexts.TribalNames = tribal;
            }
            _effectSprites?.ApplyPalette(_tribePalette);
            if (_info != null)
            {
                _info.Style.TribeBars = Populous.UI.Theme.HudTribeColours.Table(_tribePalette);
            }

            if (_hud?.Scanner != null)
            {
                _hud.Scanner.TribeColours = System.Array.Empty<Color32>(); // BindScanner takes the new colours
            }
        }

        // A match built by the setup builder, kept as the AI's match (ai.* console commands, inspector).
        private Match NewMatch(LevelDefinition level, bool spectate = false, Populous.Data.Skirmish.SkirmishSetup skirmish = null,
            System.Collections.Generic.IReadOnlyList<Populous.Data.Skirmish.AiSeat> aiSeats = null, ulong? seed = null)
        {
            Match match = _setup.Build(level, spectate, skirmish, aiSeats, seed, out Populous.AI.AiExtension ai, out bool spectating);
            _aiSeats = aiSeats;
            _spectating = spectating;
            _aiExtension = ai;
            _aiMatch = match;
            return match;
        }

        private Populous.Presentation.Terrain.ObjectShadowMap _objectShadows;

        // The objects' ground shadows of the match: rebuilt on building and scenery events.
        private void BindObjectShadows(Match match)
        {
            if (_objectShadows != null)
            {
                _runner.RemoveListener(_objectShadows);
            }

            _objectShadows = new Populous.Presentation.Terrain.ObjectShadowMap(match.View.Map.Metrics);
            _runner.AddListener(_objectShadows);
            _objectShadows.Sight = _sight;
            _terrain.ObjectShadows = _objectShadows;
        }

        // F13.12 PR C: what the viewer is shown under the grey fog, and, under the line-of-sight rule, the land and its scorch
        // as the viewer knows them (null: the live ones).
        private readonly Populous.Presentation.Fog.ViewerSight _sight = new Populous.Presentation.Fog.ViewerSight();
        private Populous.Presentation.Fog.ViewGrid _viewGrid;
        private Populous.Presentation.Fog.SightedScorch _sightedScorch;

        // The land to draw of a new match: the live map, or a copy the viewer's sight and memory keep.
        private MapGrid BindSight(Match match)
        {
            bool remembered = match.View.Visibility?.Memory != null;
            _viewGrid = remembered ? new Populous.Presentation.Fog.ViewGrid(match.View.Map) : null;
            _sightedScorch = remembered ? new Populous.Presentation.Fog.SightedScorch(match.View.ScorchedLand, match.View.Map.Metrics) : null;
            _terrainEvents.Land = _viewGrid;
            SyncSight();
            return _viewGrid != null ? _viewGrid.Grid : match.View.Map;
        }

        // Before everything drawn from the viewer's sight: the regions of land that show something else now.
        private void SyncSight()
        {
            Match match = _runner != null ? _runner.Match : null;
            _sight.Refresh(match?.View.Visibility, FogViewer);
            if (_models?.Context != null)
            {
                _models.Context.Sight = _sight;
            }

            _sightedScorch?.Sync(_sight);
            if (_viewGrid == null)
            {
                return;
            }

            System.Collections.Generic.IReadOnlyList<Populous.Simulation.Terrain.CellRegion> changed = _viewGrid.Sync(_sight);
            if (_terrain.Grid != _viewGrid.Grid)
            {
                return; // not on screen yet: bound whole
            }

            for (int i = 0; i < changed.Count; i++)
            {
                _terrain.Refresh(changed[i]);
                _hud?.Scanner?.RefreshLand(changed[i]);
            }
        }

        // The tribe whose fog is on screen; a spectator sees all, or as a tribe does (key T).
        private TribeId FogViewer => _spectating ? _spectator?.Eyes ?? TribeId.Neutral : _localPlayer?.Tribe ?? TribeId.Neutral;

        private readonly Populous.Presentation.Fog.FogOfWarView _fog = new Populous.Presentation.Fog.FogOfWarView();

        // F13.12 PR B: the viewer's fog of war for every world shader, before the terrain draws (order 100). A spectator sees all.
        private void RefreshFog()
        {
            Match match = _runner != null ? _runner.Match : null;
            TribeId viewer = FogViewer;
            // The volume wherever the 3D view is drawn, also on the way in and out of the globe (which draws the same fog itself).
            _fog.Camera = _worldView == null || _worldView.Shows3D ? _camera : null;
            _fog.Ground = _picker; // the fog's floor follows the drawn land over the edge's slope
            _fog.Refresh(match?.View.Visibility, viewer, _terrain != null ? _terrain.Look?.Fog : null,
                _terrain != null ? _terrain.Scale.UnitsPerHeight : 1f / 256f, Time.unscaledDeltaTime, Time.unscaledTimeAsDouble);
            if (_targets != null)
            {
                _targets.SeesAll = viewer.IsNeutral;
            }

            bool all = _spectating && viewer.IsNeutral; // F19.7 Q5 a: every tribe's people and buildings
            if (_hud?.Scanner != null)
            {
                _hud.Scanner.Dots.ShowAll = all;
            }

            if (_worldView != null)
            {
                _worldView.Markers.ShowHiddenPeople = all;
                _worldView.Markers.ShowHiddenBuildings = all;
            }

            if (_effectViews != null)
            {
                _effectViews.FogViewer = viewer;
            }

            if (_matchAudio != null)
            {
                _matchAudio.FogViewer = viewer;
            }

            if (_picker != null)
            {
                _picker.Fog = _fog.Mask.BlackOn ? _fog : null; // the pointer meets the land where it is drawn (the floor)
                _picker.DeckUnits = _fog.DeckUnits;
            }

        }

        private readonly Populous.Presentation.Terrain.FootprintTracker _footprintTracker = new Populous.Presentation.Terrain.FootprintTracker();
        private bool _showFootprints = true;

        // The original's option "Footsteps": turned off it forgets the marks, turned on it starts with none.
        private void BindFootprints(Match match) =>
            _terrain.Footprints = _showFootprints ? new Populous.Presentation.Terrain.Footprints(match.View.Map.Metrics) : null;

        private void RefreshFootprints()
        {
            if (_terrain.Footprints != null && _runner.Match != null)
            {
                _footprintTracker.Update(_runner.Match.View, _sight, _terrain.Footprints);
            }
        }

        private void RefreshObjectShadows()
        {
            if (_objectShadows != null && _runner.Match != null
                && _objectShadows.TryRebuild(_runner.Match.View, out Populous.Simulation.Terrain.CellRegion changed))
            {
                _terrain.Refresh(changed);
            }
        }

        // Shows and runs a new match (any recording or replay of the previous one ends).
        private void Run(Match match, LevelDefinition level, long gridMs, int? startSpeed = null)
        {
            ApplyTribeLooks(match);
            _replays?.Drop();
            _info?.Clear();
            var session = new MatchSession(match, new TickScheduler(match.View.Rate));
            int speed = startSpeed ?? Flow.GameFlow.Services?.Settings?.GameSpeed ?? GameSpeed.Normal; // a skirmish preset wins (Q4 a)
            session.SetSpeed(new GameSpeed(Mathf.Clamp(speed, GameSpeed.Normal, GameSpeed.MaxNormal))); // gameplay.gameSpeed (a save sets its own)
            _sink = new CommandSink(match, session);
            _runner.Bind(match, session);
            DropConsoles();
            _consoles.Add(new SimulationConsoleCommands(_sink, match.View, session, _log, _consoleTribe));
            _consoles.Add(new EntityConsoleCommands(_sink, match.View, _log, _consoleTribe));
            _consoles.Add(new Populous.DevConsole.Simulation.OrderConsoleCommands(match.View));
            if (ReferenceEquals(match, _aiMatch) && _aiExtension?.System != null)
            {
                _consoles.Add(new Populous.DevConsole.Ai.AiConsoleCommands(_aiExtension.System, _aiExtension.Characters, (tribe, mode, layer) =>
                {
                    if (_aiOverlay == null)
                    {
                        return false;
                    }

                    _aiOverlay.Tribe = Populous.Core.Identity.TribeId.FromRaw(tribe);
                    _aiOverlay.Layer = layer;
                    _aiOverlay.Show = (Populous.Presentation.Diagnostics.AiDebugOverlay.Mode)mode;
                    return true;
                }, _sink, _consoleTribe));
            }

            _consoles.Add(new Populous.DevConsole.Navigation.NavConsoleCommands(match.View, (layer, mode) =>
            {
                if (_navOverlay != null)
                {
                    _navOverlay.Layer = layer;
                    _navOverlay.Show = (Populous.Presentation.Navigation.NavDebugOverlay.Mode)mode;
                }
            }));
            _seed = match.Setup.Seed;
            _level = level;
            _saveTiming?.OnMatch(match);
            BindLevelStatus(match, level);
            if (_saves != null)
            {
                _consoles.Add(new Populous.DevConsole.Saving.SaveConsoleCommands(
                    name => _saves.Save(name, Populous.Data.Saving.SaveOrigin.Manual), _saves.Quick, _saves.List, _saves.RequestLoad, _saves.Verify));
            }

            MapGrid land = BindSight(match);
            BindViews(level, land, gridMs);
            BindObjectShadows(match);
            BindFootprints(match);
            _terrain.Scorched = _sightedScorch != null ? (Populous.Simulation.Terrain.IScorchedLandView)_sightedScorch : match.View.ScorchedLand;
            DropEffects();
            Shader effectShader = _effectParticleShader != null ? _effectParticleShader : Shader.Find("Populous/EffectParticle");
            if (effectShader != null)
            {
                // F10.3: the cues of effects, statuses and deaths, drawn with the imported strips.
                _cueCatalogue ??= Populous.Presentation.Effects.EffectCueCatalogue.LoadFromResources();
                if (_effectSprites == null)
                {
                    _effectSprites = Populous.Presentation.Effects.EffectSpriteSet.Load(GameAssets.Current.Sprites);
                    _effectSprites.ApplyPalette(_tribePalette);
                }

                _effectViews = new Populous.Presentation.Effects.EffectViewSystem(_cueCatalogue, _effectSprites, land, _terrain.Scale, effectShader)
                {
                    Palette = _tribePalette, // F19.4.5: swarms in the owner's colour
                };
                _runner.AddListener(_effectViews);
                _effectViews.Sounds = _matchAudio; // F14.3: the cues' sounds
                _chimneys = new Populous.Presentation.Buildings.ChimneySmokeView(_chimneyRules, _terrain.Scale, _effectViews,
                    GameAssets.Current.Sprites); // drawn in the effects' batch
            }
            if (_matchAudio != null)
            {
                _matchAudio.Bind(match.View, level.World); // F14.7: the ambience of the level's world look
                if (_models?.Context != null)
                {
                    _models.Context.Sounds = _matchAudio; // F14.7: the sites' loop sounds (stone head)
                }
                _runner.AddListener(_matchAudio); // F14.5: voices and event sounds (added once)
            }

            _models?.Bind(match);
            _people?.Bind(match);
            BindController(match, level);
            _consoleTribe.Tribe = _localPlayer.Tribe;
            _selectionConsole = _consoles.Add(new SelectionConsoleCommands(_sink, match.View, _localPlayer.Tribe, _log));
            _consoles.Add(new Populous.DevConsole.Simulation.WoodConsoleCommands(_sink, match.View, _consoleTribe));
            _consoles.Add(new Populous.DevConsole.Tribes.SiteConsoleCommands(_sink, match.View, _consoleTribe));
            _consoles.Add(new Populous.DevConsole.Tribes.TribeConsoleCommands(match.View));
            _consoles.Add(new Populous.DevConsole.Spectator.SpectatorConsoleCommands(() => _spectator?.Director,
                on => _spectator?.SetDirector(on), tribe => _spectator?.Lock(tribe), () => _spectator?.Intent));
            _consoles.Add(new Populous.DevConsole.Buildings.BuildingConsoleCommands(_sink, match.View, _consoleTribe));
            _consoles.Add(new Populous.DevConsole.Simulation.EffectConsoleCommands(_sink, match.View, _consoleTribe));
            _consoles.Add(new Populous.DevConsole.Simulation.SpellConsoleCommands(_sink, match.View, _consoleTribe));
            _consoles.Add(new Populous.DevConsole.Simulation.FogConsoleCommands(_sink, match.View, _consoleTribe));
            _inspector.Bind(ReferenceEquals(match, _aiMatch) ? _aiExtension?.System : null, _localPlayer.Tribe);
            if (_spectating)
            {
                // The AI inspector (F6) stays shut until asked for.
                _panel.Status = "Spectating (all AI): " + _panel.Status;
            }

            BindSpectator(match);
        }

        // The level status panel (key S) and the end screen show the counters of this match.
        private void BindLevelStatus(Match match, LevelDefinition level)
        {
            if (_tally != null)
            {
                _runner.RemoveListener(_tally);
            }

            _tally = _saves?.Tally;
            _levelStatus = null;
            _levelStatusOn = false;
            if (_tally != null)
            {
                _runner.AddListener(_tally);
                _levelStatus = new LevelStatusSource(match.View, _tally, string.IsNullOrEmpty(level.Name) ? level.Id : level.Name,
                    () => _matchMenus != null ? _matchMenus.Result : 0, spell => _hud?.SpellIcon(spell));
            }

            if (_matchMenus != null)
            {
                _matchMenus.Status = _levelStatus;
            }
        }

        // F19.7 PR B: the spectator's auto-director (feed, hotspots, director, camera rig) on a watched match; none otherwise.
        private void BindSpectator(Match match)
        {
            if (_spectator != null)
            {
                _runner.RemoveListener(_spectator.Feed);
                _spectator = null;
            }

            _spectatorPlans = null;

            if (!_spectating || _planetCamera == null)
            {
                BindSpectatorHud(); // nothing to show
                return;
            }

            if (_spectatorCatalog == null)
            {
                try
                {
                    _spectatorCatalog = BakedContentReader.ReadSpectatorDirector();
                }
                catch (System.Exception e) when (e is System.IO.IOException || e is ContentFormatException)
                {
                    Debug.LogWarning("[LevelViewer] spectator director data not read (" + e.Message + "): it only tours the bases");
                    _spectatorCatalog = Populous.Data.Spectator.SpectatorCatalog.Empty;
                }
            }

            _spectator = new Populous.App.Spectating.SpectatorSession(_spectatorCatalog, match.View, new PlanetSpectatorCamera(_planetCamera),
                ObserveTribe, _localPlayer != null ? _localPlayer.Tribe : TribeId.Neutral);
            _runner.AddListener(_spectator.Feed);
            Populous.AI.AiSystem ai = ReferenceEquals(match, _aiMatch) ? _aiExtension?.System : null;
            _spectatorPlans = ai != null ? new Populous.App.Spectating.AiIntentView(ai) : null;
            _spectator.Intent.View = _spectatorPlans; // F19.7 PR D: the AI's waves, plan bubbles and tribe cards
            BindSpectatorHud();
        }

        // F19.7 PR C: the event feed and the director's badge read the session (none: hidden).
        private void BindSpectatorHud()
        {
            if (_hud == null)
            {
                return;
            }

            Populous.App.Spectating.SpectatorSession session = _spectator;
            _hud.SpectatorFeed.Log = session?.Log;
            _hud.SpectatorFeed.Catalog = session?.Catalog;
            _hud.SpectatorFeed.Clock = session != null ? () => session.NowMs : (System.Func<long>)null;
            _hud.SpectatorBadge.Director = session?.Director;
            _hud.SpectatorBadge.Log = session?.Log;
            _hud.SpectatorPlans.Plans = session != null ? _spectatorPlans : null; // PR D: P10 bubbles (key I) ...
            _hud.SpectatorCard.Plans = session != null ? _spectatorPlans : null; // ... and the P9 card's plan line
            _hud.SpectatorCard.Director = session?.Director;
            _hud.SpectatorStats.Stats = session?.Stats; // P14: Tab screen and end summary
            _hud.SpectatorSummary.Stats = session?.Stats;
            _hud.SpectatorSummary.Highlights = session?.Highlights;
            _hud.SpectatorSummary.Catalog = session?.Catalog;
            _hud.SpectatorCard.Clock = session != null ? () => session.NowMs : (System.Func<long>)null;
            Populous.Spectator.IncidentTrack incidents = session?.Incidents; // P16: the league incidents' names in the feed
            _hud.SpectatorTexts.IncidentName = incidents != null ? incidents.NameOf : (System.Func<int, string>)null;
            if (session == null)
            {
                SetCinema(false);
            }
        }

        // F19.7 P12 (key H while spectating): the HUD hidden but the director's badge; the 3D view takes the whole screen.
        private void SetCinema(bool on)
        {
            if (_hud == null || _hud.Root.Cinema == on)
            {
                return;
            }

            _hud.Root.Cinema = on;
            _hud.SpectatorBadge.Cinema = on;
            _hud.SpectatorStats.Cinema = on;
            _hud.SpectatorSummary.Cinema = on;
            _hud.ApplyViewport(_camera);
        }

        // F4.9: the console's sim.* commands act on the match on screen only.
        private void DropConsoles()
        {
            _consoles.Clear();
            _selectionConsole = null;
        }

        // The terrain, sky, picker and camera of the level on screen (the look switch rebinds them, the match stays).
        private void BindViews(LevelDefinition level, MapGrid grid, long gridMs)
        {
            var watch = Stopwatch.StartNew();
            WorldAsset world = null;
            WorldCatalog worlds = GameAssets.Current.Worlds(_worlds);
            if (worlds != null)
            {
                worlds.TryGet(level.World, out world);
            }

            _terrain.Bind(grid, world);
            _picker = new TerrainPicker(grid, _terrain.Scale);
            BindBoxView(grid);
            if (world != null && (world.Sky != null || world.HasSkyLayers))
            {
                _sky.Bind(world);
            }
            else
            {
                _sky.Unbind();
            }

            long meshMs = watch.ElapsedMilliseconds;
            _planetCamera.Bind(grid.Metrics, level.Camera, HumanStartCell(level, grid.Metrics), _camera, _terrain, _sky);
            _panel.Status = level.Id + " (" + level.World + (world == null ? ", not imported" : string.Empty) + "): grid " + gridMs
                + " ms, meshes " + meshMs + " ms";
            BindScanner();
            Debug.Log("[LevelViewer] " + _panel.Status);
        }

        // Session keys from the control map, all submitted as commands (F4.4, F6.1): P pause, N one tick, Shift + = / −
        // faster / slower as the original. Viewer-only debug keys: R / F raise / lower land, M walk (F5.10).
        private void Update()
        {
            _controls?.SetGlobeEnabled(_worldView != null && _worldView.Active); // its Spin keys are the camera's arrows otherwise
            if (_saves != null)
            {
                _saves.Observe(_runner != null ? _runner.Match : null);
                if (_saves.TakePendingLoad(out string save))
                {
                    if (!LoadSave(save))
                    {
                        Notice("orig.1816"); // the match on screen goes on
                    }
                }

                _saveTiming?.TickAutosave();
            }

            _hud?.ApplyViewport(_camera);
            // The effects' shake of the last drawn turn, shown by the camera (order 50) on top of its state.
            if (_planetCamera != null)
            {
                _planetCamera.Shake = _effectViews != null ? _effectViews.CameraShake : default;
            }

            // While the console is open, the keys are its text, not game controls.
            // While the console is open the keyboard only types (QuantumConsole.Instance is null outside singleton mode).
            bool consoleOpen = ConsoleOpen();
            _inspector.BindText();
            _inspector.RightInset = consoleOpen ? 300f : 10f;
            bool typing = consoleOpen || _inspector.Typing; // the inspector's fields also take the keyboard
            if (_overlay != null && _controls != null && _controls.Controls.Debug.Overlay.WasPressedThisFrame())
            {
                _overlay.SetVisible(!_overlay.Visible); // F3
            }

            Flow.MenuServices menus = Flow.GameFlow.Services;
            Vector2 menuPointer = _controls != null ? _controls.PointerPosition : Vector2.zero;
            bool menusOpen = menus != null && (menus.Host.Stack.BlocksWorld || menus.TakesInput(menuPointer));
            _escapeFree = !typing && !menusOpen && menus != null && menus.Host.KeyFrame != Time.frameCount && !WorldViewActive
                && (_spellMode == null || !_spellMode.IsActive) && (_buildMode == null || !_buildMode.IsActive);
            _matchMenus?.Update();
            _saveTiming?.FrameUpdate(menus == null || menus.Host.Stack.Count == 0); // the pause menu's shot is for its own saves

            bool spaceTaken = TickEndSequence(typing, menusOpen);
            StepIntro();
            _controls?.SetGameplayEnabled(!typing && !menusOpen && (_endSequence == null || !_endSequence.HoldsInput));
            PlaceConsole(consoleOpen);
            if (_hud != null)
            {
                // The spectator's tribe bar: only while the match is watched (live or its replay, F19.7 P15), never in the
                // globe.
                _hud.Spectator.Active = _spectating && !WorldViewActive;
                _hud.Spectator.Locked = _spectator != null ? _spectator.Director.Locked : TribeId.Neutral;
                _hud.SpectatorFeed.Active = _hud.Spectator.Active; // F19.7 P8
                _hud.SpectatorPlans.Active = _hud.Spectator.Active && _spectatorBubbles; // P10, key I
                _hud.SpectatorCard.Active = _hud.Spectator.Active; // P9
                bool ended = _spectator != null && _spectator.Stats.Over; // the match's end, not the watched tribe's
                bool summaryScreen = _matchMenus != null && _matchMenus.SummaryOpen;
                _hud.SpectatorSummary.Active = _spectator != null && ended && !summaryScreen; // P14
                _hud.SpectatorStats.Active = _spectator != null && _spectatorStats && !_hud.SpectatorSummary.Active;
                _hud.LevelStatus.Status = _levelStatus;
                _hud.LevelStatus.Active = _levelStatusOn && !WorldViewActive && !summaryScreen;
                _hud.SpectatorBadge.SeesAsTribe = _spectator != null && !_spectator.Eyes.IsNeutral;
                _hud.SpectatorBadge.Active = _spectator != null && !WorldViewActive; // P11, also in cinema mode
            }

            // F19.7: the auto-director moves the camera on real time; it waits while the globe, a menu, the console,
            // the end or a pause holds (the camera's glide does not run then either).
            _spectator?.Update((int)(Time.unscaledDeltaTime * 1000f), !WorldViewActive && !typing && !menusOpen
                && _runner != null && !_runner.IsPaused && (_endSequence == null || !_endSequence.HoldsInput));

            MatchSession session = _runner != null ? _runner.Session : null;
            if (session == null || _sink == null || _controls == null)
            {
                return;
            }

            _replays?.ApplySessionCommands(session);

            if (typing || menusOpen || spaceTaken)
            {
                _hud?.Spectator.TakeChoice(out _); // a press under a menu or the console is dropped, not applied on closing
                return;
            }

            PopulousControls.SessionActions keys = _controls.Controls.Session;
            PopulousControls.GameActions game = _controls.Controls.Game;
            PopulousControls.DebugActions debug = _controls.Controls.Debug;
            if (keys.Pause.WasPressedThisFrame())
            {
                _sink.Submit(new SetPausedCommand(!session.IsPaused), ViewerOrigin);
            }

            UnityEngine.InputSystem.InputActionMap sessionKeys = keys.Get();
            if (sessionKeys.FindAction("QuickSave")?.WasPressedThisFrame() == true)
            {
                _saveTiming?.QuickSave(); // F17.3 A1: F9
            }

            if (sessionKeys.FindAction("QuickLoad")?.WasPressedThisFrame() == true)
            {
                _saveTiming?.QuickLoad(); // F17.3 A1: F8
            }

            if (keys.LevelStatus.WasPressedThisFrame())
            {
                _levelStatusOn = !_levelStatusOn; // The original S, 0x63 TOGGLE_LEVEL_STATISTICS
            }

            if (keys.SkipAnnouncement.WasPressedThisFrame())
            {
                _hud?.Announcements.Skip();
            }

            bool watchingLive = _spectator != null && !session.IsPaused;
            if (watchingLive && _controls.Controls.Spectator.Next.WasPressedThisFrame())
            {
                _spectator.Next(); // F19.7: N while a watched match runs = the next hotspot
            }
            else if (!ReplayPlaying && _spectator == null && _playerSink != null && _localPlayer != null && !session.IsPaused
                && _controls.Controls.Selection.ReleaseGuards.WasPressedThisFrame())
            {
                // Paused, N is the debug step.
                _playerSink.Submit(new Populous.Simulation.Commands.Orders.ReleaseGuardsCommand(), new CommandOrigin(_localPlayer.Tribe, CommandSource.Human));
            }
            else if (!watchingLive && session.IsPaused && debug.Step.WasPressedThisFrame())
            {
                _sink.Submit(new StepTicksCommand(1), ViewerOrigin); // paused: one tick (debug key: editor / development builds)
            }

            if (keys.ToggleFullscreen.WasPressedThisFrame())
            {
                Screen.fullScreen = !Screen.fullScreen; // 1.5's Alt + Enter (the options keep their saved mode for the next start)
            }

            int multiplier = session.Speed.Multiplier;
            int faster = keys.SpeedUp.WasPressedThisFrame() ? 1 : 0;
            int slower = keys.SpeedDown.WasPressedThisFrame() ? 1 : 0;
            int wanted = Mathf.Clamp(multiplier + faster - slower, GameSpeed.Normal, Mathf.Max(multiplier, GameSpeed.MaxNormal));
            if (wanted != multiplier)
            {
                _sink.Submit(new SetGameSpeedCommand(wanted), ViewerOrigin);
            }

            // F13.5: Return shows or leaves the World View (the scanner's right click shows it too); Shift / Ctrl + Return at
            // once (the original action 0xc5).
            if (game.WorldViewInstant.WasPressedThisFrame())
            {
                ToggleWorldViewInstant();
            }
            else if (game.WorldView.WasPressedThisFrame())
            {
                ToggleWorldView();
            }

            ReadCameraKeys();

            if (debug.Panel.WasPressedThisFrame())
            {
                _panel.Toggle();
            }

            if (debug.Inspector.WasPressedThisFrame())
            {
                _inspector.Visible = !_inspector.Visible; // F6: the AI inspector
            }

            // F13.12 Q6: T sees as the locked tribe does; also on the globe, which draws the same fog. (1–8 wait for the 3D view:
            // another tribe's panel binds the controls anew, which leaves the globe.)
            if (_spectator != null && _controls.SpectatorSight.WasPressedThisFrame())
            {
                _spectator.ToggleSight();
            }

            // F13.5: the globe owns Esc, the arrows / WASD and the mouse; the 3D view's keys (cast / build mode, land) wait.
            if (WorldViewActive)
            {
                return;
            }

            // F6.8: F12 hands the local seat to the level's next tribe (viewer only), to try the selection as each of them.
            if (!ReplayPlaying && debug.NextTribe.WasPressedThisFrame())
            {
                SwitchLocalTribe();
            }

            // The spectator's tribe bar: the tribe pressed there is watched from now on (as F12, without the AI inspector).
            if (_hud != null && _hud.Spectator.TakeChoice(out TribeId watched))
            {
                if (_spectator != null)
                {
                    _spectator.ToggleLock(watched); // F19.7: the bar's tribe also keeps the director on it (again: free)
                }
                else
                {
                    ObserveTribe(watched);
                }
            }

            // F19.7: D turns the auto camera on / off; 1–8 keep it on a tribe (the group keys are not read while spectating).
            if (_spectator != null)
            {
                if (_controls.SpectatorDirector.WasPressedThisFrame())
                {
                    _spectator.ToggleDirector();
                }

                int digit = _controls.PressedNumberKey(TribeId.MaxTribes);
                if (digit > 0)
                {
                    _spectator.ToggleLock(TribeId.FromRaw(digit));
                }

                if (_hud != null && _controls.SpectatorCinema.WasPressedThisFrame())
                {
                    SetCinema(!_hud.Root.Cinema); // P12: H
                }

                if (_controls.SpectatorPlans.WasPressedThisFrame())
                {
                    _spectatorBubbles = !_spectatorBubbles; // P10 (Q9 b): I, off by default
                }

                if (_controls.SpectatorStats.WasPressedThisFrame())
                {
                    _spectatorStats = !_spectatorStats; // P14: Tab
                }

                // P8: a click on a feed line shows its hotspot (or glides there).
                if (_hud != null && _hud.SpectatorFeed.TakeJump(out Populous.Spectator.SpectatorLogEntry line))
                {
                    _spectator.JumpTo(in line);
                }
            }

            // A replay's land changes are its own: raising land during playback would only make it diverge.
            // F5.10: tribe 1 walks straight to the centre of the picked cell.
            if (!ReplayPlaying && _hasPick && debug.WalkHere.WasPressedThisFrame())
            {
                var centre = WorldCoord.FromUnits(_pickedCell.X * MapMetrics.UnitsPerCell + (MapMetrics.UnitsPerCell / 2),
                    _pickedCell.Z * MapMetrics.UnitsPerCell + (MapMetrics.UnitsPerCell / 2));
                _sink.Submit(new DebugWalkCommand(1, centre), ViewerOrigin);
            }

            // T1: Esc leaves cast mode (as a right click).
            if (!ReplayPlaying && _spellMode != null && _spellMode.IsActive && game.Cancel.WasPressedThisFrame())
            {
                _spellMode.Cancel();
                return;
            }

            if (!ReplayPlaying && _buildInput != null && _buildInput.ReadKeys())
            {
                return;
            }

            bool raise = debug.RaiseLand.WasPressedThisFrame();
            if (!ReplayPlaying && _hasPick && (raise || debug.LowerLand.WasPressedThisFrame()))
            {
                int amount = raise ? RaiseAmount : -RaiseAmount;
                _sink.Submit(new DebugRaiseLandCommand(_pickedCell.X, _pickedCell.Z, amount), ViewerOrigin);
            }
        }

        // F3.12: the cell under the mouse, picked on the bent terrain (runs after the camera and the terrain moved).
        // F5.6: the people are placed first, from the same camera.
        private void LateUpdate()
        {
            SyncSight();
            RefreshObjectShadows();
            RefreshFootprints();
            RefreshFog();
            RefreshPeople();
            if (_matchAudio != null)
            {
                PlanetCameraState camera = _planetCamera.State;
                _matchAudio.Paused = _runner != null && _runner.IsPaused; // F14.10 (Q7)
                _matchAudio.Update(camera.FocusX, camera.FocusZ, camera.Heading, WorldViewMutesWorld, Time.unscaledDeltaTime);
            }

            if (_picker == null || _controls == null)
            {
                return;
            }

            _picker.Swell = _terrain.Swell;
            _picker.WaterStep = _terrain.WaterStep;
            _picker.WaterFraction = _terrain.WaterFraction;
            Transform eye = _camera.transform;
            Ray ray = _camera.ScreenPointToRay(_controls.PointerPosition);
            bool hit = _picker.TryPick(ray, _terrain.Focus, _terrain.Curvature, _terrain.ViewDisc, eye.right, eye.up, eye.forward,
                PickDistanceCells, out WorldCoord position, out CellCoord cell, out Vector3 drawn);
            _hasPick = hit;
            _pickedCell = cell;
            int pickedHeight = hit ? _terrain.Grid.Heights[cell.X, cell.Z] : 0;
            _panel.ShowPick(hit, cell, pickedHeight, position);
            if (_panel.ShowPickMarker || _marker != null)
            {
                Marker().gameObject.SetActive(hit && _panel.ShowPickMarker);
                Marker().position = drawn;
            }
            UpdateSelection();

            // F13.9: Esc that nothing else took (cast / build mode, the globe, a menu) opens the pause menu.
            // The pause menu opens one frame later, after the game view was shot for its Save screen (F17.3 L2).
            if (_escapeFree && _controls.Controls.Game.Cancel.WasPressedThisFrame())
            {
                if (!ReplayPlaying && _spectator == null && _playerSink != null && _localPlayer != null && _runner.Match != null
                    && _runner.Match.View.Selection.CountOf(_localPlayer.Tribe) > 0)
                {
                    // The original: Esc with followers selected deselects them first (key map K8); the next Esc opens the menu.
                    _playerSink.Submit(new Populous.Simulation.Commands.Selection.ClearSelectionCommand(),
                        new CommandOrigin(_localPlayer.Tribe, CommandSource.Human));
                }
                else if (_matchMenus != null)
                {
                    _saveTiming?.Shoot(() => _matchMenus?.OpenPause());
                }
            }
        }

        // A one-line notice in the messages (a text key of the menus' texts).
        private void Notice(string key)
        {
            Flow.MenuServices menus = Flow.GameFlow.Services;
            _hud?.Messages?.Notice(menus != null && menus.Host.Look.Has(key) ? menus.Host.Look.Get(key) : key);
        }

        private bool _escapeFree;
        private Flow.MatchMenus _matchMenus;
        private MatchEndSequence _endSequence;

        // The end of the level: defeat flashes and thunders, the end camera, cheers, banner and Space.
        private void BindEndSequence()
        {
            UnbindEndSequence();
            var scene = new EndSequenceScene(() => _sky, () => _matchAudio, () => _planetCamera) { TribeColour = FlashColour };
            _endSequence = new MatchEndSequence(_localPlayer.Tribe, scene, null, (uint)Random.Range(1, int.MaxValue));
            _runner.AddListener(_endSequence);
            _matchMenus.PressVisible = () => _endSequence != null && _endSequence.PressVisible(Time.unscaledTimeAsDouble);
        }

        private void UnbindEndSequence()
        {
            if (_endSequence == null)
            {
                return;
            }

            _runner?.RemoveListener(_endSequence);
            _endSequence.Reset(); // clears a flash still showing
            _endSequence = null;
            if (_hud != null)
            {
                _hud.EndBanner.Result = 0;
                _hud.EndBanner.Visible = false;
            }
        }

        // Each frame: the sequence on real time, the banner, and Space after the end (true: Space was the end's).
        private bool TickEndSequence(bool consoleOpen, bool menusOpen)
        {
            if (_endSequence == null)
            {
                return false;
            }

            Populous.Simulation.IWorldView view = _runner != null && _runner.Match != null ? _runner.Match.View : null;
            if (view != null)
            {
                _endSequence.TicksPerUpdate = view.Definitions.Converter.TicksPerUnit;
            }

            double now = Time.unscaledTimeAsDouble;
            _endSequence.Tick(now);
            if (_hud != null)
            {
                _hud.EndBanner.Result = _endSequence.Result;
                _hud.EndBanner.Visible = _endSequence.BannerVisible(now, _matchMenus != null && _matchMenus.SummaryOpen);
            }

            // With the end screen open (a menu) Space still is the end's: it leaves the level.
            bool free = !menusOpen || (_matchMenus != null && _matchMenus.SummaryOpen && Flow.GameFlow.Services != null
                && Flow.GameFlow.Services.Host.Stack.Count == 1);
            return _controls != null && !consoleOpen && free && _controls.Controls.End.Continue.WasPressedThisFrame()
                && _matchMenus != null && _matchMenus.PressSpace();
        }

        // The defeat flash takes the tribe's scanner circle colour.
        private Color FlashColour(TribeId tribe)
        {
            Populous.UI.Scanner.ScannerPresenter scanner = _hud?.Scanner;
            if (scanner != null && scanner.TryCircleColour(tribe.Index, out Color32 circle))
            {
                return circle;
            }

            return _people?.Tribes != null ? _people.Tribes.Get(tribe).Colour : Color.white;
        }

        // F13.9 / F13.10: the menus of this match (pause, options, end screen) and the open message as the menus' dialog.
        private void BindMenus()
        {
            Flow.MenuServices services = Flow.GameFlow.Ensure();
            if (_matchMenus != null)
            {
                _runner.RemoveListener(_matchMenus);
                _matchMenus.Dispose();
            }

            System.Action restart = _restart; // the loader of this match (a skirmish is not in the baked list: _selected is -1)
            _matchMenus = new Flow.MatchMenus(services.Host, _localPlayer.Tribe,
                p => _sink?.Submit(new SetPausedCommand(p), ViewerOrigin), () => _runner != null && _runner.IsPaused,
                restart, () =>
                {
                    if (_gameMode)
                    {
                        Flow.GameFlow.ToMainMenu();
                    }
                });
            _matchMenus.Status = _levelStatus;
            _runner.AddListener(_matchMenus);
            services.MatchSaves = _saves; // F17.3 S.7: the Save and Load screens save and load this match
            BindEndSequence();
            if (_hud?.Messages != null)
            {
                _hud.Messages.Menus = services.Host;
                _hud.Messages.SaveRequested = () => services.Saves.OpenSave(null); // F17.3 A4: the message box's Save
                MatchMessagesScale(services);
            }

            if (_hud != null)
            {
                // F13.11.6: <key=Action/Path> shows the keys bound now (rebinds included).
                _hud.RichContext.Keys = path =>
                {
                    string keys = services.Rebind?.DisplayOf(path);
                    return string.IsNullOrEmpty(keys) || keys == "—" ? null : keys;
                };
            }

            services.Host.Sounds = (Populous.UI.Audio.IUiSound)_matchAudio ?? Populous.UI.Audio.UiSoundPort.Silent; // F14.6: menu clicks
        }

        // The message dialog grows from its icon: the menus use the HUD's scale while a match is on.
        private void MatchMessagesScale(Flow.MenuServices services)
        {
            Populous.UI.Messages.MessagePresenter stack = _hud?.Messages?.Stack;
            services.Host.Scale = stack != null ? () => stack.ScaleOrOne : (System.Func<float>)null;
        }

        // F13.9: the options the match uses (gameplay values, key overrides), now and whenever they change.
        private void ApplySettings()
        {
            Flow.MenuServices services = Flow.GameFlow.Ensure();
            services.Binder.Changed -= OnSettingsChanged;
            services.Binder.Changed += OnSettingsChanged;
            OnSettingsChanged();
        }

        private void OnSettingsChanged()
        {
            Settings.GameSettings s = Flow.GameFlow.Services?.Settings;
            if (s == null)
            {
                return;
            }

            _matchAudio?.ApplySettings(s); // F14.10
            ApplyViewSettings(s);
            _playerSettings.KeepSelectionAfterOrder = s.KeepSelection;
            _playerSettings.ShowDestinationMarker = s.DestinationMarker;
            _playerSettings.ShowSpellTargetCell = s.SpellTargetCell;
            _playerSettings.DoubleClickSeconds = s.DoubleClickMs / 1000f;
            if (_controls != null && _appliedBindings != s.Bindings)
            {
                _appliedBindings = s.Bindings;
                if (!_controls.Bindings.Load(s.Bindings))
                {
                    Debug.LogWarning("[Settings] key bindings unreadable: defaults.");
                }
            }
        }

        private string _appliedBindings;
        private string _hudTheme;

        // PR B (first release): the options the camera and the HUD read: edge scrolling, tooltip delay, theme.
        private void ApplyViewSettings(Settings.GameSettings s)
        {
            if (s == null)
            {
                return;
            }

            if (_planetCamera != null)
            {
                PlanetCameraSettings camera = _planetCamera.Settings;
                camera.EdgeScrollPixels = s.EdgeScroll ? 1 : 0;
                camera.SetGlide(s.CameraInertia == "none" ? CameraGlide.None
                    : s.CameraInertia == "original" ? CameraGlide.Original : CameraGlide.Short);
                camera.FlipRotation = s.FlipRotation;
                camera.SwapRotateMove = s.SwapRotateMove;
            }

            _cursorSize = s.CursorSizeStep;
            _planetStyle = s.PlanetTransition == "soft" ? Populous.Presentation.WorldView.WorldViewStyle.Soft
                : s.PlanetTransition == "none" ? Populous.Presentation.WorldView.WorldViewStyle.None : Populous.Presentation.WorldView.WorldViewStyle.Full;
            _fog.Volumetric = s.VolumetricFog;
            if (_showFootprints != s.Footprints)
            {
                _showFootprints = s.Footprints;
                if (_runner != null && _runner.Match != null)
                {
                    BindFootprints(_runner.Match);
                }
            }

            if (_hud == null)
            {
                return;
            }

            _hud.Tooltips.PanelDelaySeconds = s.TooltipDelayMs / 1000f;
            _hud.Root.Scaler.Size = s.InterfaceSize / 100f;
            string theme = MatchHudInstaller.ThemeFor(s.Theme);
            if (theme != _hudTheme)
            {
                _hudTheme = theme;
                _hud.Root.UseTheme(MatchHudInstaller.LoadTheme(theme));
            }
        }

        /// <summary>Path of the clip table in the editor.</summary>

        // F14.2: the sounds of the match (nothing plays yet: F14.3).
        private void LoadAudio()
        {
            _audio = MatchAudioContent.Load(GameAssets.Current.Clips(_audioClips));
            EnsureAudioListener();
            _matchAudio = MatchAudio.Create(_audio, transform);
            if (_matchAudio != null)
            {
                _audioConsole = new AudioConsoleCommands(_matchAudio); // F14.10
                QFSW.QC.QuantumRegistry.RegisterObject(_audioConsole);
            }
        }

        // 2D voices still need one listener in the scene (the camera's, or one added to it).
        private void EnsureAudioListener()
        {
            if (FindAnyObjectByType<AudioListener>(FindObjectsInactive.Include) == null && _camera != null)
            {
                _camera.gameObject.AddComponent<AudioListener>();
            }
        }

        private MatchAudioContent _audio;
        private MatchAudio _matchAudio;
        private AudioConsoleCommands _audioConsole;

        // F14.6: an interface sound of the match's input (placement, rotation).
        private void UiSound(Populous.Data.Audio.UiSound sound) => _matchAudio?.Play(sound);

        /// <summary>The match's sounds and audio rules (F14.2).</summary>
        internal MatchAudioContent AudioContent => _audio;

        // F5.5 – F5.7: the people of the match on screen, drawn from the imported sheets.
        private void CreatePeopleViews()
        {
            IAppearanceAssetSource assets = GameAssets.Current.Appearance(_appearanceAssets);
            Shader shader = _entitySpriteShader != null ? _entitySpriteShader : Shader.Find("Populous/EntitySprite");
            Shader batchShader = _entitySpriteBatchShader != null ? _entitySpriteBatchShader : Shader.Find("Populous/EntitySpriteBatch");
            _people = PeopleViews.Create(assets, batchShader, _log);
            _runner.AddListener(_people.Registry);

            // F5.8, F5.9: scenery and buildings, in the same registry.
            Shader modelShader = _entityModelShader != null ? _entityModelShader : Shader.Find("Populous/EntityModel");
            _models = ModelViews.Create(assets, modelShader, _people.Tribes, _people.Registry, _log, new GameObject("Models").transform,
                shader, _people.UnitsPerPixel);
        }

        private void RefreshPeople()
        {
            _hasFrame = false; // the box and the beam need this frame's camera
            if (_people == null || _terrain.Grid == null || _runner.Match == null)
            {
                return;
            }

            Transform eye = _camera.transform;
            var frame = new CameraFrame(_planetCamera.State.Heading, eye.position, eye.right, eye.up, _terrain.Focus,
                _terrain.ViewDisc.RadiusCells, _terrain.Grid.Metrics.CellsPerSide, _terrain.Curvature.RadiusCells);
            _frame = frame;
            _hasFrame = true;
            if (_models != null && _models.Context != null && _picker != null)
            {
                // Vehicles ride the drawn sea swell (the same surface the picker uses).
                _picker.Swell = _terrain.Swell;
                _picker.WaterStep = _terrain.WaterStep;
                _picker.WaterFraction = _terrain.WaterFraction;
                _models.Context.Surface = _picker;
            }

            _models?.Context?.SiteClock.Advance((_runner.Match.View.Tick + (double)_runner.Alpha)
                / System.Math.Max(1, _runner.Match.View.Definitions.Converter.TicksPerUnit));
            using (ModelsMarker.Auto())
            {
                _models?.Refresh(_runner.Alpha, frame, _people.Sizing, _planetCamera.View.EyeDistanceCells);
            }

            if (_faces == null && _models != null && _models.Context != null)
            {
                _faces = new Populous.Presentation.Buildings.FlyingFacesView(_models.Context); // the faces broken off buildings
            }

            using (FacesMarker.Auto())
            {
                _faces?.Refresh(_runner.Match.View, frame, _runner.Alpha);
            }

            if (_wrecks == null && _models != null && _models.Context != null)
            {
                _wrecks = new Populous.Presentation.Buildings.SinkingWrecksView(_models.Context); // the wrecks of sunk buildings
            }

            _wrecks?.Refresh(_runner.Match.View, frame, _runner.Alpha);
            if (_scaffolds == null && _models != null && _models.Context != null)
            {
                _scaffolds = new Populous.Presentation.Buildings.VehicleScaffoldsView(_models.Context); // the vehicles huts are making (F12)
            }

            _scaffolds?.Refresh(_runner.Match.View, frame);
            if (_hunterBodies == null && _models != null && _models.Context != null)
            {
                _hunterBodies = new Populous.Presentation.Models.HunterBodiesView(_models.Context); // the flying hunters' 3D bodies
            }

            using (HuntersMarker.Auto())
            {
                _hunterBodies?.Refresh(_runner.Match.View, frame, _runner.Alpha, -1, _runner.Session != null && _runner.Session.IsPaused); // wings on the anim clock, held in pause
            }

            // The smokes first: their quads are drawn in the effects' batch at the end of the effects' refresh.
            if (_localPlayer != null)
            {
                using (ChimneysMarker.Auto())
                {
                    _chimneys?.Refresh(_runner.Match.View, _localPlayer.Tribe, frame, _people.Sizing, _people.UnitsPerPixel,
                        _planetCamera.View.EyeDistanceCells, Time.unscaledTimeAsDouble);
                }
            }

            if (_models != null && _models.Context != null && _effectViews != null)
            {
                Populous.Presentation.Models.ModelPuffs dust = _models.Context.Dust;
                _effectViews.StartOnGround(_runner.Match.View, dust.Rules.Cue, dust.Pending); // the sites' dust
                dust.Clear();
                Populous.Presentation.Models.ModelPuffs splashes = _models.Context.Splashes;
                _effectViews.StartOnGround(_runner.Match.View, splashes.Rules.Cue, splashes.Pending); // sinking wrecks' and scenery's splashes
                splashes.Clear();
            }

            using (EffectsMarker.Auto())
            {
                _effectViews?.Refresh(_runner.Match.View, frame, _people.Sizing, _people.UnitsPerPixel, _planetCamera.View.EyeDistanceCells, _runner.Alpha);
            }

            if (_effectViews != null && _effectViews.Jolts.Count > 0)
            {
                _models?.ApplyJolts(_effectViews.Jolts); // bent from the next drawn frame
                _effectViews.ClearJolts();
            }
            if (_terrain != null)
            {
                _terrain.DynamicLight = _effectViews?.LightBoosts;
            }
            if (_people.IsAvailable)
            {
                using (PeopleMarker.Auto())
                {
                    _people.Refresh(_runner.Alpha, frame, _planetCamera.View.EyeDistanceCells);
                }
            }
        }

        // F6.3 – F6.5: brackets, box floor and beam, drawn with the shared style.
        private void CreateSelectionViews()
        {
            _selectionStyle = GameAssets.Current.Selection(_selectionStyle);
            if (_selectionStyle == null)
            {
                _selectionStyle = SelectionStyle.CreateDefault();
                _ownsSelectionStyle = true;
            }

            _overlayMaterial = NewMaterial(_screenOverlayShader, "Populous/ScreenOverlay");
            _groundOverlayMaterial = NewMaterial(_groundOverlayShader, "Populous/GroundOverlay");
            _beamMaterial = NewMaterial(_selectionBeamShader, "Populous/SelectionBeam");
            if (_overlayMaterial != null)
            {
                _selectionOverlay = new SelectionOverlay(_camera, _selectionStyle, _overlayMaterial);
                _cursor = new GameCursorView(_camera, _selectionStyle, _overlayMaterial) { OnGui = true };
            }

            // T1: the spell panel, the cast pointer and the range ring (sprites: Populous > Import > Spell UI sprites).
            if (_hud == null)
            {
                _hudTheme = MatchHudInstaller.ThemeFor(Flow.GameFlow.Services?.Settings?.Theme); // PR B: the options' theme
                _hud = new MatchHudInstaller(transform, _hudTheme, _infoStyle);
                _hud.PauseLabel.IsShown = () => _runner != null && _runner.IsPaused && !_runner.Session.IsAtStop // not the replay's end hold
                    && (_matchMenus == null || !_matchMenus.HoldsPauseQuietly);
                ApplyViewSettings(Flow.GameFlow.Services?.Settings);
            }

            if (_controls != null)
            {
                _hud.Keys ??= new HudKeysReader(_controls);
            }

            _spellCursor = new Populous.Presentation.Spells.SpellCursorView(GameAssets.Current.Sprites);
            if (_overlayMaterial != null)
            {
                _ring = new Populous.Presentation.Spells.SpellRangeRingView(_camera, _overlayMaterial, GameAssets.Current.Sprites);
                _targetCell = new Populous.Presentation.Spells.SpellTargetCellView(_camera, _ring.Material);
            }

            if (!_spellCursor.HasSprites)
            {
                Debug.LogWarning("[LevelViewer] spell UI sprites missing: run Populous > Import > Spell UI sprites.");
            }

            if (_beamMaterial != null)
            {
                _beam = new SelectionBeamView(_camera, _beamMaterial, _selectionStyle);
            }

            Shader outlineShader = _modelOutlineShader != null ? _modelOutlineShader : Shader.Find("Populous/ModelOutline");
            if (outlineShader != null)
            {
                _outline = new ModelOutlineView(_camera, outlineShader, _selectionStyle);
            }

            ModelPicker models = _people != null && _outline != null
                ? new ModelPicker(_people.Registry) { IncludeScenery = _selectionStyle.OutlineScenery }
                : null;
            _targets = new ViewerPointerTargets(_camera, _terrain, _people != null ? new PeoplePicker(_people.Registry) : null, models);
            _groupNumbers = new GroupNumberTimers(_selectionStyle);
            _runner.AddListener(_groupNumbers);
            _worldTipsLanguage = _hud.Text.Language;
            _worldTips = new Populous.UI.Tooltips.WorldTooltipTexts(_worldTipsLanguage, GameAssets.Current.Sprites);
            _info = _hud.Info; // F13.6: drawn by the HUD's popup layer
        }

        private static Material NewMaterial(Shader shader, string name)
        {
            Shader found = shader != null ? shader : Shader.Find(name);
            if (found == null)
            {
                Debug.LogWarning("[LevelViewer] shader " + name + " not found: that part of the selection is not drawn.");
                return null;
            }

            return new Material(found) { name = name, hideFlags = HideFlags.DontSave };
        }

        private void BindBoxView(MapGrid grid)
        {
            _boxView?.Dispose();
            _boxView = null;
            _preview?.Dispose();
            _preview = null;
            if (_markers != null)
            {
                _runner.RemoveListener(_markers);
            }

            // F6.7: the destination sparkles of the local tribe's orders, on this map's ground.
            _markers = new OrderMarkerView(_selectionStyle, new TerrainSampler(grid), _terrain.Scale, grid.Metrics)
            {
                LocalTribe = _localPlayer?.Tribe ?? default,
            };
            _runner.AddListener(_markers);

            // F8.3: the queued-orders number over the selection.
            _queueMarker = new OrderQueueMarker(new TerrainSampler(grid), _terrain.Scale, grid.Metrics);
            if (_groundOverlayMaterial != null)
            {
                _boxView = new GroundBoxView(new TerrainSampler(grid), _terrain.Scale, grid.Metrics, _groundOverlayMaterial, _selectionStyle);
                _preview?.Dispose();
                if (_planOutlineMaterial == null)
                {
                    _planOutlineMaterial = NewMaterial(_planOutlineShader, "Populous/PlanOutline");
                }

                _preview = _planOutlineMaterial != null
                    ? new Populous.Presentation.Buildings.PlanOutlineView(new TerrainSampler(grid), _terrain.Scale, _planOutlineMaterial)
                    : null;
            Populous.Presentation.Navigation.NavDebugOverlay.Mode shownNav = _navOverlay != null ? _navOverlay.Show : default;
            int shownLayer = _navOverlay != null ? _navOverlay.Layer : 0;
            _navOverlay = new Populous.Presentation.Navigation.NavDebugOverlay(new TerrainSampler(grid), _terrain.Scale, grid.Metrics) { Show = shownNav, Layer = shownLayer };
            Populous.Presentation.Diagnostics.AiDebugOverlay shownAi = _aiOverlay;
            _aiOverlay = new Populous.Presentation.Diagnostics.AiDebugOverlay(new TerrainSampler(grid), _terrain.Scale, grid.Metrics);
            if (shownAi != null)
            {
                _aiOverlay.Show = shownAi.Show;
                _aiOverlay.Tribe = shownAi.Tribe;
                _aiOverlay.Layer = shownAi.Layer;
            }
            }

            if (_targets != null)
            {
                _targets.Picker = _picker;
            }
        }

        // The local player of a new match: the level's human tribe (or the one F12 picked), its commands through the match's sink.
        private void BindController(Match match, LevelDefinition level, TribeId tribe = default)
        {
            DropController();
            _localPlayer = tribe.IsNeutral ? LocalPlayer.ForLevel(level) : new LocalPlayer(tribe);
            _playerSink = _spectating ? new SpectatorCommandSink(_sink, match.Commands.Registry) : (ICommandSink)_sink;
            _targets.World = match.View;
            _targets.Tribe = _localPlayer.Tribe;
            _groupCamera ??= new ViewerGroupCamera(_planetCamera);
            _groupCamera.World = match.View;
            _groupCamera.Tribe = _localPlayer.Tribe;
            if (_groupNumbers != null)
            {
                _groupNumbers.Clear();
                _groupNumbers.LocalTribe = _localPlayer.Tribe;
            }

            if (_markers != null)
            {
                _markers.Clear();
                _markers.LocalTribe = _localPlayer.Tribe;
            }

            if (_effectViews != null)
            {
                _effectViews.LocalTribe = _localPlayer.Tribe;
            }

            if (_people != null)
            {
                _people.Viewer = _localPlayer.Tribe;
            }

            if (_matchAudio != null)
            {
                _matchAudio.Viewer = _localPlayer.Tribe;
            }

            _controller = new PlayerController(new CommandIssuer(_playerSink, _localPlayer, _playerSettings), _playerSettings, match.View.Selection,
                _targets, match.View.Map.Metrics, _groupCamera);
            _buildMode = new Populous.Input.Buildings.BuildModeController(_playerSink, _localPlayer, match.View);
            _buildInput = new Populous.Input.Buildings.BuildModeInput(_buildMode, _controls, _targets,
                Populous.Presentation.Buildings.PlanOutlineView.MaxFootprintCells, UiSound);
            // The local player's guard post markers (view only, like the original's): placed, removed and guarded through the
            // build mode and the pointer, aged by the match's turns.
            _guardMarkers = new Populous.Presentation.Guard.GuardPostMarkers(match.View.GuardGroups.Rules.MarkerTurns) { LocalTribe = _localPlayer.Tribe };
            _runner.AddListener(_guardMarkers);
            _buildMode.Markers = _guardMarkers;
            _targets.GuardPosts = _guardMarkers;
            _spellMode = new Populous.Input.Spells.SpellModeController(_playerSink, _localPlayer, match.View);
            _spellInput = new Populous.Input.Spells.SpellModeInput(_spellMode, _controls, _targets, ground => _markers?.AddClick(ground));
            _cameraPort = new PlanetCameraPort(_planetCamera, match.View.Map.Metrics) {
                Blocked = () => WorldViewActive,
                Override = () => WorldViewActive ? _worldView.ScannerFocus : (Vector3?)null,
            };
            _runner.AddListener(new ArmageddonCamera(_cameraPort, match.View.Map.Metrics)); // F11.5.8: the camera to the arena
            if (_hud != null)
            {
                _hud.MessageCamera = new MatchCameraGoTo(_planetCamera, () => _worldView); // F13.7 / F13.11.5: message zooms and returns, also out of the globe
            }

            if (_hud != null)
            {
                _hud.Sounds = (Populous.UI.Audio.IUiSound)_matchAudio ?? Populous.UI.Audio.UiSoundPort.Silent; // F14.6
            }

            if (_hud != null)
            {
                // The reward and shaman-death announcements play their own interface sounds in step with their flights.
                _hud.Announcements.Sounds = _matchAudio;
                _hud.Announcements.Sprites = _effectSprites;
                _hud.Announcements.Models = _models?.Context;
                if (_effectViews != null)
                {
                    _effectViews.AnnouncerSounds = true;
                }
            }

            if (_hud?.Messages != null)
            {
                _hud.Messages.PerTribe = _spectating; // F19.7 Q13: one message queue per tribe, the watched one's shown
            }

            _hud?.Bind(match.View, _localPlayer.Tribe, _playerSink, _runner, _cameraPort);
            _cameraKeys ??= new Populous.App.Matches.MatchCameraKeys(_planetCamera, () => _worldView) { Sounds = sound => _matchAudio?.Play(sound) };
            _cameraKeys.Reset();
            _panelKeys ??= new Populous.App.Matches.PanelKeys(_controls?.Controls.Panel.Get());
            _panelKeys.Bind(match.View);
            if (_hud != null)
            {
                BindMenus();

                BindScanner();
                _hud.Actions.Game ??= new PanelGameActions(this);
                _hud.SelectionPort.Focus ??= p => _planetCamera?.PanTo(p); // panel right clicks: the zoom-to pan
                if (_hud.Panel != null)
                {
                    _hud.Panel.Portraits = _people;
                }
            }
        }

        // Also the frame the globe was left on, so the right click that picked a cell does not reach the 3D view too. Thing
        // sounds are refused in the World View, not on the way back down nor in the level intro's globe (the intro releases the
        // world before the dive ends, and the site's first wave must be heard).
        private bool WorldViewMutesWorld
        {
            get
            {
                if (!WorldViewActive)
                {
                    _introGlobe = false;
                    return false;
                }

                if (_introGlobe)
                {
                    return false;
                }

                Populous.Presentation.WorldView.WorldViewPhase phase = _worldView.Transition.Phase;
                return phase != Populous.Presentation.WorldView.WorldViewPhase.Unbend && phase != Populous.Presentation.WorldView.WorldViewPhase.SwapOut
                    && phase != Populous.Presentation.WorldView.WorldViewPhase.Dive;
            }
        }

        private bool WorldViewActive => _worldView != null && (_worldView.Active || _worldViewLeftFrame == Time.frameCount);

        // F13.11.5: the message icons work over the globe once it is up (not while it comes or goes).
        private bool GlobeTakesMessages => _worldView != null && _worldView.Active && _worldView.Phase == Populous.Presentation.WorldView.WorldViewPhase.Globe;

        // The globe leaves the pointer to the open menus (the message box over the globe, F13.11.5) and to the message icons.
        private bool MenusTakeInput()
        {
            Flow.MenuServices menus = Flow.GameFlow.Services;
            return menus != null && (menus.Host.Stack.BlocksWorld || menus.TakesInput(_controls != null ? _controls.PointerPosition : Vector2.zero));
        }

        // F13.5: the scanner's world colours (the look switch rebinds the terrain: called again then), tribe colours and its right click.
        private void BindScanner()
        {
            Populous.UI.Scanner.ScannerPresenter scanner = _hud?.Scanner;
            if (scanner == null)
            {
                return;
            }

            scanner.Land = _viewGrid?.Grid; // F13.12: under the grey fog, as the viewer knows it
            if (_people?.Tribes != null && scanner.TribeColours.Length == 0)
            {
                var colours = new Color32[Populous.Core.Identity.TribeId.MaxTribes];
                for (int i = 0; i < colours.Length; i++)
                {
                    colours[i] = _people.Tribes.Get(Populous.Core.Identity.TribeId.FromIndex(i)).Colour;
                }

                scanner.TribeColours = colours;
            }

            scanner.Alerts = _hud.Messages?.Queue; // F13.7: alert pings (spectating: the watched tribe's queue, Q13)
            scanner.Arrivals = _hud.Messages?.Arrivals; // E7: one stronger ring when an alert comes
            if (_worldView != null)
            {
                _worldView.Markers.Alerts = _hud.Messages?.Queue;
            }
            if (_hud.Messages?.Stack != null)
            {
                _hud.Messages.Stack.BarColour ??= scanner.TryCircleColour;
                _hud.RichContext.TribeColours ??= scanner.TryCircleColour; // <tribe=N> in rich texts (F13.11.6)
            }
            scanner.Look = ScannerWorldLook.Of(_terrain);
            scanner.WorldView ??= ToggleWorldView;
        }

        // F13.5: the World View (the planet over the 3D view); the planet camera's input waits until it is back.
        private void ToggleWorldViewInstant()
        {
            if (_intro.Active)
            {
                return;
            }

            if (_worldView != null && _worldView.Active)
            {
                _worldView.Stop();
                return;
            }

            ShowWorldView(true);
        }

        // Key map PR D2: the original's camera keys, Shift + L (stay selected) and Backspace (the last message again), for the
        // local player (none while watching); and every frame the following and the turn to north.
        private void ReadCameraKeys()
        {
            if (_cameraKeys == null || _spectator != null || _localPlayer == null || _runner == null || _runner.Match == null)
            {
                return;
            }

            Populous.Simulation.IWorldView world = _runner.Match.View;
            PopulousControls.CameraActions cam = _controls.Controls.Camera;
            InputAction[] go = _goToPointKeys ??= new[] { cam.GoToPoint1, cam.GoToPoint2, cam.GoToPoint3, cam.GoToPoint4 };
            if (GlobeTakesMessages && !_intro.Active)
            {
                // From the globe: it turns to the place and goes down there (0.1.7; the original waits for the 3D view).
                for (int i = 0; i < go.Length; i++)
                {
                    if (go[i].WasPressedThisFrame())
                    {
                        _cameraKeys.GoToPoint(i);
                    }
                }

                if (_controls.Controls.Selection.ZoomToShaman.WasPressedThisFrame())
                {
                    _cameraKeys.GoToShaman(world, _localPlayer.Tribe);
                }
                else if (cam.GoToSite.WasPressedThisFrame())
                {
                    _cameraKeys.GoToSite(world, _localPlayer.Tribe);
                }
                else if (cam.GoToAlarm.WasPressedThisFrame())
                {
                    _cameraKeys.GoToAlarm(_matchAudio?.Alarm, world.Map.Metrics);
                }
            }
            else if (!WorldViewActive)
            {
                InputAction[] set = _setPointKeys ??= new[] { cam.SetPoint1, cam.SetPoint2, cam.SetPoint3, cam.SetPoint4 };
                for (int i = 0; i < set.Length; i++)
                {
                    if (set[i].WasPressedThisFrame())
                    {
                        _cameraKeys.SetPoint(i); // The original Shift + Z / X / C / V, 0x1e … 0x21
                    }
                    else if (go[i].WasPressedThisFrame())
                    {
                        _cameraKeys.GoToPoint(i); // Z / X / C / V, 0x22 … 0x25
                    }
                }

                if (cam.TrackAngel.WasPressedThisFrame())
                {
                    _cameraKeys.Track(world, _localPlayer.Tribe, true); // Shift + #, 0x61
                }
                else if (cam.Track.WasPressedThisFrame())
                {
                    _cameraKeys.Track(world, _localPlayer.Tribe, false); // #, 0x60
                }

                if (cam.GoToSite.WasPressedThisFrame())
                {
                    _cameraKeys.GoToSite(world, _localPlayer.Tribe); // H, 0x96
                }

                if (cam.GoToAlarm.WasPressedThisFrame() && (_buildMode == null || !_buildMode.IsActive))
                {
                    // with a plan up Space turns the plan only
                    _cameraKeys.GoToAlarm(_matchAudio?.Alarm, world.Map.Metrics); // Space, 0x59
                }

                if (cam.Reorient.WasPressedThisFrame())
                {
                    _cameraKeys.Reorient(); // numpad 0, 0xae
                }
            }

            if (!ReplayPlaying && _playerSink != null)
            {
                // D3: the 1.5's actions with no default key press the panel's buttons (spells, buildings, select by type).
                _deselectAll ??= () => _playerSink?.Submit(new Populous.Simulation.Commands.Selection.ClearSelectionCommand(),
                    new CommandOrigin(_localPlayer.Tribe, CommandSource.Human));
                _panelKeys?.Read(world, _localPlayer.Tribe, _hud?.Actions, _deselectAll);
            }

            if (_controls.Controls.Selection.ToggleKeepSelection.WasPressedThisFrame())
            {
                ToggleKeepSelection(); // Shift + L, 0xb4
            }

            if (_controls.Controls.Session.LastMessage.WasPressedThisFrame() && (_controls.Modifiers & ModifierKeys.Shift) == 0)
            {
                // Shift + Backspace is the previous selection
                _hud?.Messages?.ReopenLast(); // Backspace, 0xaf
            }

            _cameraKeys.Update(world, Time.unscaledDeltaTime);
        }

        // Shift + L: the "stay selected" option on / off, saved, with the original's notice.
        private void ToggleKeepSelection()
        {
            Flow.MenuServices services = Flow.GameFlow.Services;
            Settings.GameSettings s = services?.Settings;
            if (s == null)
            {
                return;
            }

            services.Binder.SetKeepSelection(!s.KeepSelection);
            Notice(s.KeepSelection ? "ui.notice.keepSelectionOn" : "ui.notice.keepSelectionOff");
        }

        private void ToggleWorldView()
        {
            if (_intro.Active)
            {
                return; // the level intro has the globe
            }

            if (_worldView != null && _worldView.Active)
            {
                _worldView.Leave();
                return;
            }

            ShowWorldView(false);
        }

        // The level intro (mode 1): the globe up at once, 16 cells east of the start, the game held; after 4 frames it turns
        // down onto the start (as a right click there), and 16 frames later the game runs.
        private void StepIntro()
        {
            if (_introPending)
            {
                _introPending = false;
                StartIntro();
            }

            if (!_intro.Active)
            {
                return;
            }

            if (_worldView == null || !_worldView.Active || _runner == null || !_runner.HasMatch)
            {
                EndIntro();
                return;
            }

            switch (_intro.Step(Time.unscaledDeltaTime, _planetCamera.Settings))
            {
                case LevelIntroStep.Descend:
                    _worldView.LeaveTo(_introTarget);
                    break;
                case LevelIntroStep.Release:
                    EndIntro();
                    break;
            }
        }

        private void StartIntro()
        {
            if (_planetCamera == null || _terrain == null || _terrain.Grid == null || !_planetCamera.Settings.LevelIntro
                || (_benchmark != null && _benchmark.IsRunning))
            {
                return;
            }

            PlanetCameraState state = _planetCamera.State;
            int units = _terrain.Grid.Metrics.WorldUnits;
            _introTarget = new Vector2(state.FocusX / (float)MapMetrics.UnitsPerCell, state.FocusZ / (float)MapMetrics.UnitsPerCell);
            PlanetCameraState off = state;
            int offset = Mathf.RoundToInt(_planetCamera.Settings.IntroOffsetCells * MapMetrics.UnitsPerCell);
            off.FocusX = (((state.FocusX + offset) % units) + units) % units;
            _planetCamera.SetState(off);
            if (!ShowWorldView(true))
            {
                _planetCamera.SetState(state);
                return;
            }

            _runner.Held = true;
            _introGlobe = true; // its World View lets the world's sounds through (WorldViewMutesWorld)
            _intro.Start();
        }

        private void EndIntro()
        {
            _intro.Stop();
            if (_runner != null)
            {
                _runner.Held = false;
            }
        }

        // Puts the World View up (shown: at once, for the level intro); false when it cannot.
        private bool ShowWorldView(bool shown)
        {
            if (_worldView == null)
            {
                _worldView = gameObject.AddComponent<WorldViewMode>();
                _worldView.Sprites = GameAssets.Current.Sprites;
                _worldView.InputSource = _controls != null ? new GlobeInputReader(_controls) : null;
                _worldView.InputBlocked = () => ConsoleOpen() || MenusTakeInput();
                _worldView.PointerBlocked = p => _hud?.Messages != null && _hud.Messages.IsOver(p);
                _worldView.ArmedSpell = () => _spellMode != null ? _spellMode.Spell : -1;
                _worldView.Markers.Alerts = _hud?.Messages?.Queue; // F13.7: alerts as growing rings on the globe
                _worldView.Markers.Arrivals = _hud?.Messages?.Arrivals; // E7
                _worldView.Left = () =>
                {
                    _worldViewLeftFrame = Time.frameCount;
                    if (_planetCamera != null && _planetCamera.InputSource == null)
                    {
                        _planetCamera.InputSource = _cameraInputBeforeWorldView;
                    }

                    _cameraInputBeforeWorldView = null;
                };
            }

            Match match = _runner?.Match;
            if (_worldView.Active || match == null || _planetCamera == null || _terrain == null || _localPlayer == null)
            {
                return false;
            }

            var colours = new Color32[Populous.Core.Identity.TribeId.MaxTribes];
            for (int i = 0; i < colours.Length && _people?.Tribes != null; i++)
            {
                colours[i] = _people.Tribes.Get(Populous.Core.Identity.TribeId.FromIndex(i)).Colour;
            }

            _worldView.Style = _planetStyle;
            _worldView.Bind(_planetCamera, _terrain);
            _worldView.BindWorld(match.View, _localPlayer.Tribe, colours);
            _worldView.Lit = _hud?.Root?.Theme == null || _hud.Root.Theme.Id != "Classic";
            if (!(shown ? _worldView.EnterShown() : _worldView.Enter()))
            {
                return false;
            }

            _cameraInputBeforeWorldView = _planetCamera.InputSource;
            _planetCamera.InputSource = null;
            _controls?.SetGlobeEnabled(true); // now, not next frame: the globe may read this frame
            return true;
        }

        // The level's next playable tribe after the local one becomes the local player (wrapping around).
        private void SwitchLocalTribe()
        {
            Match match = _runner?.Match;
            if (match == null || _level == null || _localPlayer == null || _level.Tribes.Count == 0)
            {
                return;
            }

            int current = -1;
            for (int i = 0; i < _level.Tribes.Count; i++)
            {
                if (_level.Tribes[i].Id == _localPlayer.Tribe)
                {
                    current = i;
                }
            }

            for (int step = 1; step <= _level.Tribes.Count; step++)
            {
                TribeId next = _level.Tribes[(current + step + _level.Tribes.Count) % _level.Tribes.Count].Id;
                if (!next.IsNeutral && next != _localPlayer.Tribe)
                {
                    if (_spectator != null && !_spectator.Eyes.IsNeutral)
                    {
                        _spectator.Lock(next); // the fog on screen goes with the seat
                    }
                    else
                    {
                        ObserveTribe(next);
                    }

                    return;
                }
            }
        }

        // The local seat (or, spectating, the watched tribe) moves to tribe; the AI inspector and its overlay follow.
        private void ObserveTribe(TribeId tribe)
        {
            Match match = _runner?.Match;
            if (match == null || _level == null || tribe.IsNeutral || (_localPlayer != null && tribe == _localPlayer.Tribe))
            {
                return;
            }

            BindController(match, _level, tribe);
            if (_selectionConsole != null)
            {
                _selectionConsole.Tribe = tribe;
            }

            _consoleTribe.Tribe = tribe; // every console command now acts for the new tribe (it kept the first one before)

            _inspector.Observe(tribe);
            _log.Info(LogCategories.App, (_spectating ? "Viewer: now watching tribe " : "Viewer: the local player is now tribe ") + tribe.Raw);
        }

        private void DropController()
        {
            _worldView?.Stop(); // at once: the next level must not land on this one's camera state
            _introPending = false;
            EndIntro();
            _hud?.Unbind();
            _controller = null;
            _buildMode = null;
            if (_guardMarkers != null)
            {
                _runner.RemoveListener(_guardMarkers);
                _guardMarkers = null;
            }

            if (_targets != null)
            {
                _targets.GuardPosts = null;
                _targets.GuardPostViews = null;
            }

            _spellMode = null;
            _spellInput = null;
            _ring?.Hide();
            _buildInput = null;
            _preview?.Hide();
            if (_targets != null)
            {
                _targets.World = null;
            }

            if (_groupCamera != null)
            {
                _groupCamera.World = null;
            }

            _boxView?.Hide();
            _beam?.Hide();
            _selectionOverlay?.ClearHover();
        }

        // After the camera and the views moved: hover, gestures, box and beam, then the screen overlays.
        private void UpdateSelection()
        {
            if (_targets == null || _controls == null)
            {
                return;
            }

            bool gameplay = _controls.GameplayEnabled;
            PopulousControls.PointerActions pointer = _controls.Controls.Pointer;
            Vector2 position = _controls.ClickPosition;
            _targets.AimsSpell = _spellMode != null && _spellMode.IsActive;
            _targets.BeginFrame(position);
            double now = Time.unscaledTimeAsDouble;
            _selectionOverlay?.SetClock(now);
            PickResult hover = gameplay && !WorldViewActive ? _targets.Hover : PickResult.Nothing;
            Populous.Core.Identity.EntityId infoTarget = gameplay && !WorldViewActive ? InfoTarget(hover, position) : default;
            CellCoord? infoPost = gameplay && !WorldViewActive && infoTarget.IsNone ? InfoPost(position) : null;
            if (hover.HasUnit && _selectionOverlay != null && _targets.RiderVehicle(hover).IsNone) // no brackets on riders
            {
                Color colour = _people?.Tribes != null ? _people.Tribes.Get(hover.Owner).Colour : Color.white;
                _selectionOverlay.SetHover(hover, colour);
            }
            else
            {
                _selectionOverlay?.ClearHover();
            }

            if (gameplay && _outline != null && _localPlayer != null)
            {
                ModelView outlined = _targets.ModelHover;
                int pulse = _selectionStyle.Pulse ? SelectionPulse.Level(now) : SelectionPulse.Full;
                _outline.Draw(outlined, _localPlayer.Tribe, _runner != null ? _runner.Match?.View.Relations : null,
                    outlined != null ? _outlineFlash.Level(outlined.Id, now, pulse) : pulse);
                // F9.14: the guard post marker under the pointer (pickable in the original) is outlined too.
                if (outlined == null && _targets.PostHover.HasValue && _guardPosts != null
                    && _guardPosts.TryGetDrawn(_targets.PostHover.Value, out Mesh postMesh, out Texture postAtlas, out Matrix4x4 postToWorld))
                {
                    _outline.DrawMesh(postMesh, postAtlas, postToWorld, _outlineFlash.Level(_targets.PostHover.Value, now, pulse));
                }
            }


            // F13.11.5: with the globe up the message icons still take their clicks (zooms and returns go down to the place).
            if (_hud?.Messages != null && gameplay && !ReplayPlaying && GlobeTakesMessages
                && (pointer.Primary.WasPressedThisFrame() || pointer.Secondary.WasPressedThisFrame()) && _hud.Messages.IsOver(position))
            {
                _hud.Messages.Click(position, pointer.Primary.WasPressedThisFrame() ? 0 : 1, (_controls.Modifiers & ModifierKeys.Shift) != 0);
            }

            // A replay's match takes no commands, and the console has the keyboard while it is open.
            if (_controller != null)
            {
                if (!gameplay || ReplayPlaying || WorldViewActive)
                {
                    _controller.Cancel();
                }
                else
                {
                    // The panel's box covers its whole area (OnGUI, no GUI scaling): GUI coordinates have y down.
                    // F13.7: the message icons and the open box take their clicks first (they sit over the 3D view).
                    bool overMessages = _hud?.Messages != null && !WorldViewActive && _hud.Messages.IsOver(position);
                    if (overMessages && (pointer.Primary.WasPressedThisFrame() || pointer.Secondary.WasPressedThisFrame()))
                    {
                        _hud.Messages.Click(position, pointer.Primary.WasPressedThisFrame() ? 0 : 1, (_controls.Modifiers & ModifierKeys.Shift) != 0);
                    }

                    bool overInfo = !overMessages && _info != null && !WorldViewActive && _info.Contains(position);
                    if (overInfo && (pointer.Primary.WasPressedThisFrame() || pointer.Secondary.WasPressedThisFrame()))
                    {
                        InfoClick(position, pointer.Primary.WasPressedThisFrame() ? 0 : 1, _controls.Modifiers);
                    }

                    bool overPanel = overMessages || overInfo || OverPanel(position);
                    var frame = new PointerFrame(position, pointer.Primary.IsPressed(), pointer.Secondary.IsPressed(), _controls.Modifiers,
                        Time.unscaledTimeAsDouble, overPanel);
                    if (_spellMode != null && _spellMode.IsActive)
                    {
                        _controller.Cancel();
                        _buildInput?.Hide();
                        if (!overPanel)
                        {
                            _spellInput.Update(position, SpellTarget(hover), pointer.Primary.WasPressedThisFrame(),
                                pointer.Secondary.WasPressedThisFrame(), Time.unscaledTimeAsDouble);
                        }
                    }
                    else if (_buildMode != null && _buildMode.IsActive)
                    {
                        _controller.Cancel();
                        _buildInput.Update(position, overPanel, pointer.Primary.WasPressedThisFrame(), pointer.Secondary.WasPressedThisFrame(),
                            _hasFrame, _preview != null);
                    }
                    else
                    {
                        _buildInput?.Hide();
                        _controller.Update(frame, SelectionHeading.FromCameraRight(_camera.transform.right));
                        if (!overPanel && pointer.Secondary.WasPressedThisFrame() && _info != null && _runner.Match != null)
                        {
                            // F9.16: a right click on a thing opens its info popup (the original action 0x72); on a guard post
                            // marker, its own.
                            if (infoPost.HasValue)
                            {
                                _info.TryOpenPost(infoPost.Value);
                            }
                            else
                            {
                                _info.TryOpen(_runner.Match.View, _localPlayer.Tribe, infoTarget);
                            }
                        }

                        NoteClick();
                    }

                    // The group and selection keys in every pointer mode: with a spell armed or a building plan up they were
                    // not read, so 1 … 0 (and G, ".", B, D, N, Ctrl + L) did nothing then.
                    ReadSelectionKeys(frame.Time);
                }
            }

            if (_controller != null && _controller.HasBox && _boxView != null && _hasFrame && _picker != null)
            {
                _picker.Swell = _terrain.Swell;
                _picker.WaterStep = _terrain.WaterStep;
                _picker.WaterFraction = _terrain.WaterFraction;
                _boxView.Surface = _picker;
                _boxView.Atlas = _models != null && _models.Context != null ? _models.Context.AtlasFor(default) : null;
                _boxView.Show(_controller.Box, _frame);
                int outline = _beam != null ? _boxView.TryGetScreenOutline(_targets.Projector, _frame, _beamOutline) : 0;
                if (outline >= 2)
                {
                    _beam.Show(_beamOutline, outline);
                }
                else
                {
                    _beam?.Hide();
                }
            }
            else
            {
                _boxView?.Hide();
                _beam?.Hide();
            }

            if (_info != null && _localPlayer != null)
            {
                // F13.5: the world's popups wait while the World View is up (from its first frame to its last): hidden, kept,
                // shown again on the way back if still open.
                _hud.InfoView.Hidden = WorldViewActive;
                if (!WorldViewActive)
                {
                    _hud.Anchors.Use(_people?.Registry, _targets.Projector, _targets);
                    _guardPostAnchors.Use(_guardMarkers, _guardPosts, _targets.Projector, _targets);
                    _info.GuardPosts = _guardPostAnchors;
                    _info.HoverPost = infoPost;
                    _info.Update(_runner.Match?.View, _localPlayer.Tribe, _hud.Anchors, position, infoTarget, Time.unscaledDeltaTime,
                        Screen.height, gameplay && !ReplayPlaying);
                }

                _hud.Messages?.Update(!WorldViewActive || GlobeTakesMessages ? position : (Vector2?)null); // F13.11.5: hover in the globe too
                bool tooltipShown = gameplay;
                FeedTooltip(tooltipShown, position, infoTarget);
            }

            DrawPlanOutlines();
            DrawGuardPosts();
            AddSelectionFeedback(position, gameplay && _controller != null && !ReplayPlaying);
            _beam?.Draw();
            _selectionOverlay?.Draw();
            DrawRangeRing(gameplay, now);
            DrawSpellTargetCell(gameplay, hover, position);
            DrawCursor(position, gameplay, hover, now);
            _hoverUnit = hover.Unit;
        }

        private int _zoomedBuildingSlot = -1;

        // The camera to the local tribe's next built or rising building of `id` after the last one shown (wrapping).
        private void FocusNextBuilding(string id)
        {
            Populous.Simulation.IWorldView world = _runner?.Match?.View;
            if (world == null || _localPlayer == null || _planetCamera == null
                || !world.Definitions.TryFindBuilding(id, out Populous.Simulation.Entities.DefinitionIndex definition))
            {
                return;
            }

            Populous.Simulation.Entities.EntityPoolView<Populous.Simulation.Entities.BuildingData> buildings = world.Entities.Buildings;
            int count = buildings.HighWater;
            for (int k = 1; k <= count; k++)
            {
                int slot = (System.Math.Max(-1, _zoomedBuildingSlot) + k) % count;
                if (!buildings.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly Populous.Simulation.Entities.BuildingData building = ref buildings.Read(slot);
                if (building.Owner == _localPlayer.Tribe && building.Definition == definition
                    && building.Phase != Populous.Simulation.Entities.BuildingPhase.Plan)
                {
                    _zoomedBuildingSlot = slot;
                    _planetCamera.FocusOn(building.Transform.Position);
                    return;
                }
            }
        }

        private void PressBuilding(string id, bool primary, bool secondary)
        {
            if (_buildMode == null)
            {
                return;
            }

            if (secondary)
            {
                FocusNextBuilding(id);
                return;
            }

            if (!primary)
            {
                return;
            }

            if (id == Populous.UI.Buildings.BuildingBarOrder.GuardPost
                ? _buildMode.Pick(Populous.Input.Buildings.BuildModeController.GuardPostKey) : _buildMode.PickBuilding(id))
            {
                _spellMode?.Cancel();
            }
        }

        // The side panel's spell and building pages (plan F13.4): the same presses as the F9 bars.
        private sealed class PanelGameActions : Populous.UI.Slots.ISlotActions
        {
            private readonly LevelViewerBootstrap _owner;

            public PanelGameActions(LevelViewerBootstrap owner) => _owner = owner;

            public void Press(string source, int item, Populous.UI.Slots.SlotAction action)
            {
                bool primary = (action & Populous.UI.Slots.SlotAction.Primary) != 0;
                bool secondary = (action & Populous.UI.Slots.SlotAction.Secondary) != 0;
                if (source == Populous.UI.Slots.Sources.SpellSlotSource.SourceKind)
                {
                    var modifiers = Populous.Input.Controls.ModifierKeys.None;
                    modifiers |= (action & Populous.UI.Slots.SlotAction.Shift) != 0 ? Populous.Input.Controls.ModifierKeys.Shift : 0;
                    modifiers |= (action & Populous.UI.Slots.SlotAction.Ctrl) != 0 ? Populous.Input.Controls.ModifierKeys.Ctrl : 0;
                    _owner.PressSpell(item, primary, secondary, modifiers);
                }
                else if (source == Populous.UI.Slots.Sources.BuildingSlotSource.SourceKind)
                {
                    // item = the building's definition index, or the guard post's (BuildingSlotSource.Press)
                    Populous.Simulation.IWorldView view = _owner._runner?.Match?.View;
                    string id = item == Populous.UI.Buildings.BuildingBarOrder.GuardPostItem ? Populous.UI.Buildings.BuildingBarOrder.GuardPost
                        : view != null && (uint)item < (uint)view.Definitions.BuildingCount
                            ? view.Definitions.Building(Populous.Simulation.Entities.DefinitionIndex.FromInt(item)).Id : null;
                    if (id != null)
                    {
                        _owner.PressBuilding(id, primary, secondary);
                    }
                }
            }
        }

        private void PressSpell(int spell, bool primary, bool secondary, Populous.Input.Controls.ModifierKeys modifiers)
        {
            if (_spellMode == null || spell < 0)
            {
                return;
            }

            if (primary && _spellMode.Select(spell))
            {
                _buildMode?.Close();
            }
            else if (secondary)
            {
                _spellMode.ToggleCharging(spell, modifiers);
            }
        }

        // T1: what a cast aims at: the person under the pointer, else the vehicle, building (a plan or ruin included) or
        // scenery there, else the ground.
        private Populous.Core.Identity.EntityId SpellTarget(in PickResult hover)
        {
            if (hover.HasUnit)
            {
                return hover.Unit;
            }

            return _targets?.ModelHover != null ? _targets.ModelHover.Id : default;
        }

        // The cell the chosen spell lands on, outlined on the ground under the pointer.
        private void DrawSpellTargetCell(bool gameplay, in PickResult hover, Vector2 position)
        {
            Match match = _runner?.Match;
            if (!_playerSettings.ShowSpellTargetCell || _targetCell == null || !gameplay || match == null || _spellMode == null || !_spellMode.IsActive || !_hasFrame || ReplayPlaying
                || WorldViewActive || OverPanel(position) || !_targets.TryGround(position, out WorldCoord ground))
            {
                return;
            }

            _targetCell.Show(match.View, _spellMode.LandingPoint(SpellTarget(hover), ground), _targets.Projector, _frame, _terrain.Scale,
                SelectionStyle.Scaled(1f, _camera.pixelHeight));
        }

        // T1: the ring of the chosen spell in cast mode, else of the button under the pointer.
        private void DrawRangeRing(bool gameplay, double now)
        {
            if (_ring == null)
            {
                return;
            }

            Match match = _runner != null ? _runner.Match : null;
            int spell = _spellMode != null && _spellMode.IsActive ? _spellMode.Spell : _hud != null ? _hud.HoveredSpell : -1;
            if (!gameplay || match == null || _localPlayer == null || !_hasFrame || spell < 0 || ReplayPlaying)
            {
                _ring.Hide();
                return;
            }

            // Native pixel size, as the 1.5 draws the dots.
            _ring.Show(match.View, _localPlayer.Tribe, spell, now, _runner.Alpha, _targets.Projector, _frame, _terrain.Scale, 1f);
        }

        // F9.16: the thing under the pointer whose popup a right click or a rest opens: a person, else a building or tree, else
        // an own plan on the ground cell under the pointer (a plan has no model to pick: the original shows the same popup as
        // for the building under construction).
        private Populous.Core.Identity.EntityId InfoTarget(in PickResult hover, Vector2 position)
        {
            if (hover.HasUnit)
            {
                // A rider: his vehicle's popup (F12).
                Populous.Core.Identity.EntityId vehicle = _targets != null ? _targets.RiderVehicle(hover) : default;
                return vehicle.IsNone ? hover.Unit : vehicle;
            }

            if (_targets?.ModelHover != null)
            {
                return _targets.ModelHover.Id;
            }

            Populous.Simulation.IWorldView world = _runner?.Match?.View;
            if (world == null || _localPlayer == null || _targets == null || !_targets.TryGround(position, out WorldCoord ground)
                || !world.Footprints.TryGetBuilding(world.Map.Metrics.CellOf(ground), out int slot))
            {
                return default;
            }

            ref readonly Populous.Simulation.Entities.BuildingData building = ref world.Entities.Buildings.Read(slot);
            return building.Phase == Populous.Simulation.Entities.BuildingPhase.Plan && building.Owner == _localPlayer.Tribe
                ? world.Entities.Buildings.IdAt(slot)
                : default;
        }

        // The guard post marker drawn under the pointer, else on the ground cell under it, whose popup a right click or a rest
        // opens, or null.
        private CellCoord? InfoPost(Vector2 position)
        {
            Populous.Simulation.IWorldView world = _runner?.Match?.View;
            if (world != null && _guardMarkers != null && _targets != null && _targets.PostHover.HasValue)
            {
                return _targets.PostHover; // the marker drawn under the pointer (its model)
            }

            if (world == null || _guardMarkers == null || _targets == null || !_targets.TryGround(position, out WorldCoord ground))
            {
                return null;
            }

            CellCoord cell = world.Map.Metrics.CellOf(ground);
            return _guardMarkers.Has(cell) ? cell : (CellCoord?)null;
        }

        // F9.16: the tooltip of an own building or person under the pointer (its definition id), else none.
        // F13.6: what the tooltip box shows this frame: a HUD part (the original's texts), the F9.16 bars, or an own thing in
        // the world (or its World View marker).
        private void FeedTooltip(bool shown, Vector2 position, Populous.Core.Identity.EntityId infoTarget)
        {
            Populous.UI.Tooltips.TooltipService tips = _hud.Tooltips;
            string text = null;
            int widget = -1;
            var placement = Populous.UI.Tooltips.TooltipPlacement.Panel;
            if (!shown)
            {
            }
            else if (_hud.Messages != null && (!WorldViewActive || GlobeTakesMessages) && _hud.Messages.IsOver(position))
            {
                text = _hud.Messages.Tooltip(out widget); // F13.7: texts 954–960
            }
            else if (_hud.IsOverHud(position))
            {
                text = _hud.PanelTooltip(position, out widget);
            }
            else if (_info != null && !WorldViewActive && _info.Contains(position))
            {
                // A popup's person slots (in the original: 0x358 … 0x35b); the rest of the box shows none.
                if (_info.TrySlotTooltip(position, out Populous.UI.Text.TextKey slotKey, out widget))
                {
                    if (_slotTipText == null || !slotKey.Equals(_slotTipKey) || _slotTipVersion != _hud.Text.Version)
                    {
                        _slotTipKey = slotKey;
                        _slotTipVersion = _hud.Text.Version;
                        _slotTipText = _hud.Text.Get(slotKey); // made again only when the text changes
                    }

                    text = _slotTipText;
                }
            }
            else
            {
                Populous.Core.Identity.EntityId target = WorldViewActive ? _worldView.Hovered : infoTarget; // F13.5: the globe's marker
                if (_worldTips != null && !string.Equals(_worldTipsLanguage, _hud.Text.Language, System.StringComparison.Ordinal))
                {
                    _worldTipsLanguage = _hud.Text.Language; // the language changed in the options
                    _worldTips = new Populous.UI.Tooltips.WorldTooltipTexts(_worldTipsLanguage, GameAssets.Current.Sprites);
                }

                text = _worldTips?.Get(TooltipKey(target));
                widget = target.GetHashCode();
                placement = Populous.UI.Tooltips.TooltipPlacement.World;
            }

            tips.Follow(text, widget, placement, position, Time.unscaledDeltaTime);
        }

        private Populous.UI.Text.TextKey _slotTipKey;
        private string _slotTipText;
        private int _slotTipVersion;

        private string TooltipKey(Populous.Core.Identity.EntityId target)
        {
            Populous.Simulation.IWorldView world = _runner.Match?.View;
            if (world == null || _localPlayer == null || target.IsNone)
            {
                return null;
            }

            if (world.Entities.Buildings.TryRead(target, out int b))
            {
                ref readonly Populous.Simulation.Entities.BuildingData building = ref world.Entities.Buildings.Read(b);
                return building.Owner == _localPlayer.Tribe && building.Phase == Populous.Simulation.Entities.BuildingPhase.Active
                    ? world.Definitions.Building(building.Definition).Definition.Id : null;
            }

            if (world.Entities.Units.TryRead(target, out int u))
            {
                ref readonly Populous.Simulation.Entities.UnitData unit = ref world.Entities.Units.Read(u);
                return unit.Owner == _localPlayer.Tribe ? world.Definitions.Unit(unit.Definition).Id : null;
            }

            return null;
        }

        private Populous.Core.Identity.EntityId[] _shownWorshippers = new Populous.Core.Identity.EntityId[64];

        // F9.16: left on a slot selects that occupant (Shift: all of them, or none when all are), right on a slot brings the
        // camera to him, left on the house toggles dismantling.
        private void InfoClick(Vector2 position, int button, ModifierKeys modifiers)
        {
            Populous.UI.Info.ThingInfoClick click = _info.Click(position, button);
            if (_playerSink == null || _localPlayer == null || _runner.Match == null || ReplayPlaying)
            {
                return;
            }

            var origin = new CommandOrigin(_localPlayer.Tribe, CommandSource.Human);
            Populous.Simulation.IWorldView world = _runner.Match.View;
            switch (click.Kind)
            {
                case Populous.UI.Info.ThingInfoClickKind.SelectSlot:
                    if ((modifiers & ModifierKeys.Shift) != 0)
                    {
                        SelectionMode mode = AllOccupantsSelected(world, click.Target) ? SelectionMode.Toggle : SelectionMode.Add;
                        _playerSink.Submit(new Populous.Simulation.Commands.Selection.SelectOccupantCommand(click.Target, default, mode), origin);
                    }
                    else if (!click.Unit.IsNone)
                    {
                        _playerSink.Submit(new Populous.Simulation.Commands.Selection.SelectOccupantCommand(click.Target, click.Unit,
                            SelectionMode.Toggle), origin);
                    }

                    break;
                case Populous.UI.Info.ThingInfoClickKind.FocusSlot:
                    if (world.Entities.Units.TryRead(click.Unit, out int unitSlot))
                    {
                        _planetCamera.PanTo(world.Entities.Units.Read(unitSlot).Transform.Position);
                        _info.TryOpen(world, _localPlayer.Tribe, click.Unit);
                    }

                    break;
                case Populous.UI.Info.ThingInfoClickKind.Dismantle:
                    bool dismantling = world.Entities.Buildings.TryRead(click.Target, out int houseSlot)
                        && world.Entities.Buildings.Read(houseSlot).DismantleMode;
                    _playerSink.Submit(new Populous.Simulation.Commands.Orders.DismantleCommand(click.Target, !dismantling), origin);
                    break;
                case Populous.UI.Info.ThingInfoClickKind.LeaveVehicle:
                    _playerSink.Submit(new Populous.Simulation.Commands.Orders.LeaveVehicleCommand(click.Target, true), origin);
                    break;
                case Populous.UI.Info.ThingInfoClickKind.ShowOrder:
                    ShowOrder(world, click.Target, click.Order);
                    break;
                case Populous.UI.Info.ThingInfoClickKind.SelectGuards:
                    _playerSink.Submit(new Populous.Simulation.Commands.Selection.SelectGuardsCommand(click.Cell,
                        click.Unit.IsNone || !world.Selection.IsSelected(click.Unit)), origin);
                    break;
            }
        }

        // F13.8: a right click on a queued order's icon takes the camera to its place; an order about a building (build, enter)
        // also opens that building's popup.
        private void ShowOrder(Populous.Simulation.IWorldView world, Populous.Core.Identity.EntityId person, int index)
        {
            if (!world.Entities.Units.TryRead(person, out int slot) || index < 0 || index >= world.OrderQueues.Count(slot))
            {
                return;
            }

            Populous.Simulation.Orders.OrderRecord order = world.Orders.Get(world.OrderQueues.At(slot, index));
            if (world.Entities.Buildings.TryRead(order.Target, out int building))
            {
                _planetCamera.PanTo(world.Entities.Buildings.Read(building).Transform.Position); // a pan
                _info.TryOpen(world, _localPlayer.Tribe, order.Target);
            }
            else
            {
                _planetCamera.PanTo(order.Point);
            }
        }

        private bool AllOccupantsSelected(Populous.Simulation.IWorldView world, Populous.Core.Identity.EntityId building)
        {
            if (Populous.Simulation.Worship.WorshipSites.DefinitionOf(world, building) != null)
            {
                // A worship site's popup (F12.5.7): the people it lists.
                if (_shownWorshippers.Length < world.Entities.Units.HighWater)
                {
                    _shownWorshippers = new Populous.Core.Identity.EntityId[world.Entities.Units.HighWater];
                }

                int n = Populous.Simulation.Worship.WorshipSites.ListShown(world, building, _localPlayer.Tribe, _shownWorshippers);
                for (int i = 0; i < n; i++)
                {
                    if (!world.Selection.IsSelected(_shownWorshippers[i]))
                    {
                        return false;
                    }
                }

                return n > 0;
            }

            if (building.Kind == Populous.Core.Identity.EntityKind.Vehicle)
            {
                // A vehicle's popup (F12): its riders.
                if (_shownWorshippers.Length < world.Entities.Units.HighWater)
                {
                    _shownWorshippers = new Populous.Core.Identity.EntityId[world.Entities.Units.HighWater];
                }

                int riders = world.Crew.RidersOf(building, _shownWorshippers);
                for (int i = 0; i < riders; i++)
                {
                    if (!world.Selection.IsSelected(_shownWorshippers[i]))
                    {
                        return false;
                    }
                }

                return riders > 0;
            }

            if (!world.Entities.Buildings.TryRead(building, out int slot))
            {
                return false;
            }

            // The people its popup lists: a plan's builders, else the occupants.
            System.ReadOnlySpan<Populous.Core.Identity.EntityId> occupants = world.Rosters.Of(slot,
                Populous.Simulation.Queries.ThingInfoQuery.ListedRoster(in world.Entities.Buildings.Read(slot)));
            foreach (Populous.Core.Identity.EntityId unit in occupants)
            {
                if (!world.Selection.IsSelected(unit))
                {
                    return false;
                }
            }

            return occupants.Length > 0;
        }

        // F9.14: the local player's guard post markers.
        private void DrawGuardPosts()
        {
            Match match = _runner != null ? _runner.Match : null;
            if (match == null || !_hasFrame || _localPlayer == null || _models == null || _models.Context == null)
            {
                _guardPosts?.Hide();
                return;
            }

            if (_guardPosts == null)
            {
                _guardPosts = new Populous.Presentation.Guard.GuardPostView(_models.Context, null);
            }

            if (_targets != null)
            {
                _targets.GuardPostViews = _guardPosts; // picked by its shape (hover outline, popup, orders)
            }

            bool placing = _buildInput != null && _buildInput.PlacingPost;
            _guardPosts.Placing = placing ? _buildInput.Anchor : (CellCoord?)null;
            if (_guardMarkers != null)
            {
                _guardMarkers.Placing = _guardPosts.Placing;
                _guardMarkers.Update(match.View);
                if (_guardMarkers.PuffCount > 0)
                {
                    // Each marker's smoke, every 2 / 4 / 8 of its turns by how many stand.
                    for (int i = 0; _effectViews != null && i < _guardMarkers.PuffCount; i++)
                    {
                        _effectViews.StartAt(match.View, Populous.Presentation.Guard.GuardPostMarkers.SmokeCue, _guardMarkers.Puffs[i],
                            Populous.Presentation.Guard.GuardPostMarkers.SmokeHeight, _guardMarkers.PuffSpeedAt(i));
                    }

                    _guardMarkers.TakePuffs();
                }
            }

            _guardPosts.Refresh(match.View, _guardMarkers, _localPlayer.Tribe, _frame);
        }

        // F9.6 / F9.12 (D28): the outlines of the local tribe's plans and of the build preview, with the original's pieces.
        private void DrawPlanOutlines()
        {
            Match match = _runner != null ? _runner.Match : null;
            if (_preview == null || match == null || !_hasFrame || _localPlayer == null || _models == null || _models.Context == null)
            {
                _preview?.Hide();
                return;
            }

            _preview.Surface = _picker;
            _preview.Atlas = _models.Context.AtlasFor(default);
            _preview.Begin(_frame);
            Populous.Simulation.Entities.EntityPoolView<Populous.Simulation.Entities.BuildingData> buildings = match.View.Entities.Buildings;
            MapMetrics metrics = match.View.Map.Metrics;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (!buildings.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly Populous.Simulation.Entities.BuildingData building = ref buildings.Read(slot);
                if (building.Phase != Populous.Simulation.Entities.BuildingPhase.Plan || building.Owner != _localPlayer.Tribe)
                {
                    continue;
                }

                Populous.Simulation.Definitions.FootprintStats footprint = match.View.Definitions.Building(building.Definition).Footprint;
                int quarter = Populous.Simulation.Definitions.FootprintStats.QuarterOf(building.Transform.Heading);
                _preview.Add(metrics.CellOf(building.Transform.Position), footprint.Cells(quarter),
                    System.ReadOnlySpan<Populous.Simulation.Buildings.PlacementReason>.Empty, false, footprint.Entrance(quarter), false);
            }

            // F9.14: a guard post has no plan highlight; its marker follows the pointer (GuardPostView.Placing).
            if (_buildInput != null && _buildInput.Showing && _buildMode.IsActive && !_buildMode.State.IsGuardPost)
            {
                System.ReadOnlySpan<Populous.Simulation.Definitions.FootprintCell> cells = _buildMode.Cells();
                Populous.Core.Spatial.WorldOffset door =
                    match.View.Definitions.Building(_buildMode.State.Building).Footprint.Entrance(_buildMode.State.Quarter);
                _preview.Add(_buildInput.Anchor, cells.Slice(0, Mathf.Min(cells.Length, _buildInput.Count)), _buildInput.Reasons,
                    _buildInput.AllFailing, door, true);
            }

            _preview.End();
        }

        private readonly ClickFlash _outlineFlash = new ClickFlash();

        // The intents that order people onto an object with an outline.
        private static bool IsOrderOnObject(IntentKind intent) =>
            intent == IntentKind.GatherWood || intent == IntentKind.Build || intent == IntentKind.Enter || intent == IntentKind.Attack
            || intent == IntentKind.Board;

        // F6.7: a new primary click flashes the person clicked, or sparkles on the ground when it ordered nothing.
        private void NoteClick()
        {
            if (_controller.ClickCount == _clicksSeen)
            {
                return;
            }

            _clicksSeen = _controller.ClickCount;
            PointerTarget click = _controller.LastClick;
            if (click.Kind == PointerTargetKind.OwnUnit || click.Kind == PointerTargetKind.OtherUnit || click.Kind == PointerTargetKind.EnemyUnit)
            {
                _selectionOverlay?.FlashClicked(click.Unit);
            }
            else if (click.Kind == PointerTargetKind.GuardPost && _runner?.Match != null
                && (_controller.LastClickIntent == IntentKind.Guard || _controller.LastClickIntent == IntentKind.SelectGuards))
            {
                // F9.14: a guard post clicked (guard order or its guards selected) flashes its outline (in the original: 5
                // frames).
                _outlineFlash.Start(_runner.Match.View.Map.Metrics.CellOf(click.Ground), Time.unscaledTimeAsDouble, _selectionStyle.ClickFlashTicks);
            }
            else if (IsOrderOnObject(_controller.LastClickIntent))
            {
                // An order on an outlined thing (a tree, a site, a building to go in): its outline flashes like the brackets.
                _outlineFlash.Start(click.Unit, Time.unscaledTimeAsDouble, _selectionStyle.ClickFlashTicks);
            }
            else if (click.Kind == PointerTargetKind.Ground && _controller.LastClickIntent != IntentKind.Move)
            {
                _markers?.AddClick(click.Ground);
            }
        }

        // F6.7: the game's pointer while playing (the system's over the debug panel and while the console has the keyboard).
        // Over the HUD it keeps its world look, aimed at nothing: the spell pointer while casting.
        private void DrawCursor(Vector2 position, bool gameplay, in PickResult hover, double now)
        {
            bool overHud = _hud != null && _hud.IsOverHud(position);
            bool overPanel = OverDebugPanel(position);
            bool casting = _spellMode != null && _spellMode.IsActive && _spellCursor != null && _spellCursor.HasSprites && _runner.Match != null && !ReplayPlaying;
            if (casting && gameplay && !overPanel && Application.isFocused)
            {
                // T1: the spell pointer; over the spell panel the pointer alone.
                ShowSystemCursor(false);
                _cursor?.Hide();
                Populous.Simulation.IWorldView view = _runner.Match.View;
                bool hasGround = _targets.TryGround(position, out WorldCoord ground);
                Populous.Presentation.Spells.SpellCursorLook look = overHud
                    ? Populous.Presentation.Spells.SpellCursorLook.Pointer
                    : Populous.Presentation.Spells.SpellCursorChooser.Choose(view, _localPlayer.Tribe, _spellMode.Spell, hasGround,
                        _spellMode.AimPoint(SpellTarget(hover), ground));
                _spellCursor.Layout(view, _spellMode.Spell, look, position, CursorSize.ScaleOf(_cursorSize, Screen.height));
                return;
            }

            _spellCursor?.Hide();
            bool game = _cursor != null && _cursor.IsActive && gameplay && !overPanel && Application.isFocused;
            ShowSystemCursor(!game);
            if (!game)
            {
                _cursor?.Hide();
                return;
            }

            int selected = 0;
            CursorState state = default;
            if (_runner.Match != null && _localPlayer != null && !ReplayPlaying)
            {
                Populous.Simulation.IWorldView world = _runner.Match.View;
                selected = CursorChooser.ReadSelection(world, _localPlayer.Tribe, out int carriers, out int queued, out int shamans, out int riders);
                if (selected > 0)
                {
                    bool chaining = (_controls.Modifiers & ModifierKeys.Ctrl) != 0;
                    CursorTarget target = overHud ? CursorTarget.Nothing : CursorTargetAt(world, position);
                    if (target == CursorTarget.Water && riders > 0)
                    {
                        target = CursorTarget.Ground; // riders' boats and balloons go on water (the vehicle carries them)
                    }

                    state = CursorChooser.Choose(selected, carriers, queued, chaining, target, shamans);
                }
            }

            _cursor.Scale = CursorSize.ScaleOf(_cursorSize, Screen.height);
            _cursor.Draw(position, selected, in state, now);
        }

        // What the pointer is over, for its look (research SelectionAndOrders §10): a person, a tree or pile, land or water. A
        // person under the pointer is read by TargetAt from this frame's hover: an enemy gives the fight icon, like an enemy
        // building.
        private CursorTarget CursorTargetAt(Populous.Simulation.IWorldView world, Vector2 position)
        {
            PointerTarget target = _targets.TargetAt(position);
            if (OrderResolver.PlacesPatrolPoint(target.Kind, _controls.Modifiers))
            {
                // Under the fog only the land is told: the "no" sign would give away a building not seen yet.
                bool blocked = !ShoreLand.IsLandAt(world.Map, target.Ground)
                    || (_targets.IsGroundShown(target.Ground) && !world.Placement.IsFreeForPost(world.Map.Metrics.CellOf(target.Ground)));
                return blocked ? CursorTarget.GuardPostRefused : CursorTarget.GuardPost;
            }

            switch (target.Kind)
            {
                case PointerTargetKind.WoodSource:
                    if (world.Entities.Scenery.TryRead(target.Unit, out int slot)
                        && (world.Definitions.Scenery(world.Entities.Scenery.Read(slot).Definition).Roles & SceneryRoles.Pile) != 0)
                    {
                        return CursorTarget.Pile;
                    }

                    return CursorTarget.Tree;
                case PointerTargetKind.Ground:
                    // The original's move is invalid on water.
                    return ShoreLand.IsLandAt(world.Map, target.Ground) ? CursorTarget.Ground : CursorTarget.Water;
                case PointerTargetKind.OwnUnit:
                case PointerTargetKind.OtherUnit:
                    return CursorTarget.Unit;
                case PointerTargetKind.EnemyUnit:
                case PointerTargetKind.EnemyBuilding:
                    return CursorTarget.Enemy;
                case PointerTargetKind.BuildSite:
                    // A building in dismantle mode: the dismantle order.
                    return world.Entities.Buildings.TryRead(target.Unit, out int siteSlot) && world.Entities.Buildings.Read(siteSlot).DismantleMode
                        ? CursorTarget.Dismantle
                        : CursorTarget.Site;
                case PointerTargetKind.Enterable:
                    return Populous.Simulation.Buildings.HutOccupancy.FreeRoom(world, target.Unit) > 0 ? CursorTarget.Enterable : CursorTarget.Full;
                case PointerTargetKind.Vehicle:
                    return VehicleCursor(world, target.Unit);
                case PointerTargetKind.GuardPost:
                    return CursorTarget.GuardPost;
                case PointerTargetKind.WorshipSite:
                    // ON_HEAD / ON_LIBRARY only while the site can be worshipped (the same test as its popup).
                    if (Populous.Simulation.Worship.WorshipSites.TryReadout(world, target.Unit, _localPlayer.Tribe, out Populous.Simulation.Worship.SiteReadout site))
                    {
                        return site.ShamansOnly ? CursorTarget.ShamanSite : CursorTarget.WorshipSite;
                    }

                    return ShoreLand.IsLandAt(world.Map, target.Ground) ? CursorTarget.Ground : CursorTarget.Water;
                default:
                    return CursorTarget.Nothing;
            }
        }

        // F12.1.3: the board icon of the vehicle's kind (its definition's cursor), "no" when the tribe may not board it now.
        private CursorTarget VehicleCursor(Populous.Simulation.IWorldView world, Populous.Core.Identity.EntityId vehicle)
        {
            if (!world.Entities.Vehicles.TryRead(vehicle, out int slot))
            {
                return CursorTarget.Nothing;
            }

            ref readonly Populous.Simulation.Entities.VehicleData data = ref world.Entities.Vehicles.Read(slot);
            Populous.Data.Definitions.VehicleDefinition definition = world.Definitions.Vehicle(data.Definition).Definition;
            // The same test as the order (the driver's real tribe, not the tribe a disguised driver shows), plus a free seat.
            // Refused (the struck-through icon) whenever getting on would fail: full, another tribe's, out of service,
            // stranded, out at sea or under way, or out of the selected people's reach.
            bool refused = !(world is Populous.Simulation.World live)
                || !Populous.Simulation.Commands.Orders.BoardHandler.CanBoardNow(live, vehicle, _localPlayer.Tribe);
            if (definition.Cursor == "board-balloon")
            {
                return refused ? CursorTarget.BalloonRefused : CursorTarget.Balloon;
            }

            return refused ? CursorTarget.BoatRefused : CursorTarget.Boat;
        }

        private void ShowSystemCursor(bool show)
        {
            if (_cursorHidden == !show)
            {
                return;
            }

            UnityEngine.Cursor.visible = show;
            _cursorHidden = !show;
        }

        // The group keys (1 … 9, 0) and Shift + Backspace (plan F6.6), with the modifiers held now.
        private void ReadSelectionKeys(double time)
        {
            PopulousControls.SelectionActions keys = _controls.Controls.Selection;
            InputAction[] groupKeys = GroupKeys();
            if (keys.PreviousSelection.WasPressedThisFrame())
            {
                _controller.OnPreviousSelection();
                return;
            }

            ModifierKeys modifiers = _controls.Modifiers;
            ReadQueueKeys(keys, modifiers);
            for (int i = 0; _spectator == null && i < groupKeys.Length; i++)
            {
                if (groupKeys[i].WasPressedThisFrame())
                {
                    _controller.OnGroupKey(i + 1, modifiers, time);
                }
            }
        }

        // F13.8: the idle-brave key (unbound by default; Shift adds), remove the selection's last queued order (Ctrl + Delete),
        // and loop the selection's queues (Ctrl + L; on unless every selected one already loops); G guards the shaman; "." goes
        // to the shaman, B calls to arms, D scatters the selection (the original's keys, key map K2 / K5 / K8).
        private void ReadQueueKeys(PopulousControls.SelectionActions keys, ModifierKeys modifiers)
        {
            if (_playerSink == null || _localPlayer == null || _runner.Match == null)
            {
                return;
            }

            var origin = new CommandOrigin(_localPlayer.Tribe, CommandSource.Human);
            Populous.Simulation.IWorldView world = _runner.Match.View;
            if (_spectator == null && keys.ZoomToShaman.WasPressedThisFrame())
            {
                _hud?.SelectionPort.ZoomToShaman(_localPlayer.Tribe); // The original ZOOM_TO_SHAMAN, "." (key map K2)
            }

            if (_spectator == null && keys.CallToArms.WasPressedThisFrame())
            {
                _playerSink.Submit(new Populous.Simulation.Commands.Orders.CallToArmsCommand(), origin); // The original B (K5)
            }

            if (_spectator == null && keys.Scatter.WasPressedThisFrame())
            {
                _playerSink.Submit(Populous.Simulation.Commands.Orders.ScatterCommand.ForSelection(), origin); // The original D
            }

            if (keys.SelectIdle.WasPressedThisFrame())
            {
                _playerSink.Submit(Populous.Simulation.Commands.Selection.IdleSelect.Braves(world.Definitions, (modifiers & ModifierKeys.Shift) != 0),
                    origin);
            }

            if (keys.RemoveLastOrder.WasPressedThisFrame())
            {
                _playerSink.Submit(Populous.Simulation.Commands.Orders.EditQueueCommand.ForSelection(
                    Populous.Simulation.Commands.Orders.QueueEdit.RemoveLast), origin);
            }

            if (keys.GuardShaman.WasPressedThisFrame())
            {
                // G (the original net action 0x82): the selection guards the shaman; with nobody selected but her, the guards
                // stop.
                Populous.Simulation.Orders.OrderFlags keep = Populous.Simulation.Orders.OrderFlags.None;
                if (_playerSettings.KeepSelectionAfterOrder != ((_controls.Modifiers & ModifierKeys.Alt) != 0))
                {
                    keep = Populous.Simulation.Orders.OrderFlags.KeepSelection;
                }

                _playerSink.Submit(Populous.Simulation.Commands.Orders.GuardShamanCommand.ForSelection(keep), origin);
            }

            if (keys.RepeatOrders.WasPressedThisFrame())
            {
                bool all = true;
                bool any = false;
                foreach (Populous.Core.Identity.EntityId id in world.Selection.Selected(_localPlayer.Tribe))
                {
                    any = true;
                    all &= world.OrderQueues.IsRepeating(id.Index);
                }

                _playerSink.Submit(Populous.Simulation.Commands.Orders.EditQueueCommand.ForSelection(any && all
                    ? Populous.Simulation.Commands.Orders.QueueEdit.RepeatOff
                    : Populous.Simulation.Commands.Orders.QueueEdit.RepeatOn), origin);
            }
        }

        private InputAction[] GroupKeys()
        {
            PopulousControls.SelectionActions keys = _controls.Controls.Selection;
            return _groupKeys ??= new[]
            {
                keys.Group1, keys.Group2, keys.Group3, keys.Group4, keys.Group5, keys.Group6, keys.Group7, keys.Group8, keys.Group9,
                keys.Group10,
            };
        }

        // F6.7: the marks of the selected followers, the group numbers, the destination sparkles and the selected count.
        private void AddSelectionFeedback(Vector2 pointer, bool showCount)
        {
            if (_selectionOverlay == null || _localPlayer == null || _runner.Match == null)
            {
                return;
            }

            float deltaSeconds = Time.unscaledDeltaTime;
            TribeId tribe = _localPlayer.Tribe;
            CommandGroupMask shown = CommandGroupMask.None;
            if (_groupNumbers != null)
            {
                _groupNumbers.Tick(deltaSeconds, HeldGroupKeys());
                shown = _groupNumbers.Shown;
            }

            if (_hasFrame && _people != null && _people.IsAvailable)
            {
                Color colour = _people.Tribes != null ? _people.Tribes.Get(tribe).Colour : Color.white;
                _selectionOverlay.AddMarks(_people.Registry, _targets.Projector, tribe, shown, colour);
            }

            if (_markers != null)
            {
                _markers.Enabled = _playerSettings.ShowDestinationMarker;
                // The sparkle lives in game time, as the original's effect: it stops with the pause and follows the speed.
                MatchSession session = _runner.Session;
                _markers.Refresh(session == null || session.IsPaused ? 0f : deltaSeconds * session.Speed.Multiplier);
                if (_hasFrame)
                {
                    _markers.AddTo(_selectionOverlay, _targets.Projector, _frame);
                }
            }

            if (_hasFrame && _queueMarker != null)
            {
                _queueMarker.AddTo(_selectionOverlay, _runner.Match.View, tribe, _targets.Projector, _frame);
                if (_controls != null && (_controls.Modifiers & ModifierKeys.Ctrl) != 0 && !WorldViewActive)
                {
                    // F13.8: the selection's queued orders on the ground while Ctrl is held.
                    Color32 pathColour = _people?.Tribes != null ? (Color32)_people.Tribes.Get(tribe).Colour : (Color32)Color.white;
                    _queueMarker.AddPaths(_selectionOverlay, _runner.Match.View, tribe, _targets.Projector, _frame, pathColour);
                }
            }

            if (_hasFrame && _navOverlay != null)
            {
                _navOverlay.AddTo(_selectionOverlay, _runner.Match.View, _targets.Projector, _frame);
            }

            if (_hasFrame && _aiOverlay != null && _aiOverlay.Show != Populous.Presentation.Diagnostics.AiDebugOverlay.Mode.Off
                && ReferenceEquals(_runner.Match, _aiMatch))
            {
                _aiOverlay.AddTo(_selectionOverlay, _aiExtension?.System, _runner.Match.View, _targets.Projector, _frame);
            }

            bool overPanel = OverPanel(pointer);
            if (showCount && !overPanel)
            {
                _selectionOverlay.AddSelectedCount(pointer, _runner.Match.View.Selection.CountOf(tribe));
            }
        }

        private CommandGroupMask HeldGroupKeys()
        {
            if (_controls == null || !_controls.GameplayEnabled)
            {
                return CommandGroupMask.None;
            }

            InputAction[] keys = GroupKeys();
            CommandGroupMask held = CommandGroupMask.None;
            for (int i = 0; i < keys.Length; i++)
            {
                if (keys[i].IsPressed())
                {
                    held = held.With(i + 1);
                }
            }

            return held;
        }

        private void DisposeSelectionViews()
        {
            DropController();
            _selectionOverlay?.Dispose();
            _info?.Clear();
            _info = null;
            _beam?.Dispose();
            _boxView?.Dispose();
            _preview?.Dispose();
            _preview = null;
            DestroyMaterial(_planOutlineMaterial);
            _planOutlineMaterial = null;
            _outline?.Dispose();
            _outline = null;
            _cursor?.Dispose();
            _cursor = null;
            _targetCell?.Dispose();
            _targetCell = null;
            _ring?.Dispose();
            _ring = null;
            _hud?.Dispose();
            _hud = null;
            ShowSystemCursor(true);
            DestroyMaterial(_overlayMaterial);
            DestroyMaterial(_groundOverlayMaterial);
            DestroyMaterial(_beamMaterial);
            if (_ownsSelectionStyle && _selectionStyle != null)
            {
                Destroy(_selectionStyle);
            }
        }

        // Development aid: a small ball where the picked point is drawn.
        private Transform Marker()
        {
            if (_marker == null)
            {
                GameObject ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                ball.name = "Cursor marker";
                Destroy(ball.GetComponent<Collider>());
                ball.transform.localScale = new Vector3(0.3f, 0.3f, 0.3f);
                _marker = ball.transform;
            }

            return _marker;
        }

        // The human tribe's start, else the middle of the map: where the camera starts when the level names no cell.
        private static CellCoord HumanStartCell(LevelDefinition level, in MapMetrics metrics)
        {
            for (int i = 0; i < level.Tribes.Count; i++)
            {
                if (level.Tribes[i].Control == TribeControl.Human)
                {
                    return metrics.CellOf(level.Tribes[i].StartPosition);
                }
            }

            return new CellCoord(metrics.CellsPerSide / 2, metrics.CellsPerSide / 2);
        }

        // The materials made in Awake belong to this scene object.
        // The chimney smoke and the effects' views of the match that ends (a ruin's smoke and a blast are effect cues).
        private void DropEffects()
        {
            _chimneys?.Dispose();
            _chimneys = null;
            if (_effectViews != null)
            {
                _runner.RemoveListener(_effectViews);
                _effectViews.Dispose();
                _effectViews = null;
            }
        }

        private void OnDestroy()
        {
            _tribeRamps.Dispose();
            _fog.Dispose();
            _effectSprites?.Dispose(); // the tinted strip copies (first release: they leaked every match)
            if (_matchAudio != null)
            {
                _runner?.RemoveListener(_matchAudio);
                if (Flow.GameFlow.Services != null && ReferenceEquals(Flow.GameFlow.Services.Host.Sounds, _matchAudio))
                {
                    Flow.GameFlow.Services.Host.Sounds = Populous.UI.Audio.UiSoundPort.Silent; // this scene's voices go
                }

                if (_models?.Context != null && ReferenceEquals(_models.Context.Sounds, _matchAudio))
                {
                    _models.Context.Sounds = null;
                }
            }

            if (_audioConsole != null)
            {
                QFSW.QC.QuantumRegistry.DeregisterObject(_audioConsole);
                _audioConsole = null;
            }

            UnbindEndSequence();
            _matchAudio?.Dispose();
            _matchAudio = null;
            if (_matchMenus != null)
            {
                _runner?.RemoveListener(_matchMenus);
                _matchMenus.Dispose();
                _matchMenus = null;
            }

            if (Flow.GameFlow.Services != null)
            {
                Flow.GameFlow.Services.Binder.Changed -= OnSettingsChanged;
                if (ReferenceEquals(Flow.GameFlow.Services.MatchSaves, _saves))
                {
                    Flow.GameFlow.Services.MatchSaves = null; // the screens no longer save this scene's match
                }
                Flow.GameFlow.Services.Host.Scale = null;
            }

            if (_hud?.Messages != null)
            {
                _hud.Messages.Menus = null;
            }

            _benchmark?.Dispose();
            _benchmark = null;
            DropConsoles();
            DropEffects();
            if (_planetCamera != null)
            {
                _planetCamera.InputSource = null;
            }

            DisposeSelectionViews();
            _controls?.Dispose();
            _controls = null;
            _guardPosts?.Dispose();
            _guardPosts = null;
            _faces?.Dispose();
            _faces = null;
            _wrecks?.Dispose();
            _wrecks = null;
            _scaffolds?.Dispose();
            _scaffolds = null;
            _hunterBodies?.Dispose();
            _hunterBodies = null;
            _models?.Dispose();
            _people?.Dispose();
            if (_ownsMaterials)
            {
                DestroyMaterial(_terrain != null ? _terrain.Material : null);
                DestroyMaterial(_sky != null ? _sky.Material : null);
                DestroyMaterial(_sky != null ? _sky.LayersMaterial : null);
                DestroyMaterial(_sky != null ? _sky.CloudsMaterial : null);
            }

            if (_ownsLook && _look != null)
            {
                Destroy(_look);
            }
        }

        private static void DestroyMaterial(Material material)
        {
            if (material != null)
            {
                Destroy(material);
            }
        }

        private void SwitchLook(TerrainLook look)
        {
            if (_ownsLook && _look != null)
            {
                Destroy(_look);
            }

            _look = look;
            _ownsLook = true;
            _terrain.Look = look;
            _sky.Look = look;
            if (_selected < 0)
            {
                return;
            }

            PlanetCameraState camera = _planetCamera.State;
            BindViews(_level, _terrain.Grid, 0);
            _planetCamera.SetState(camera);
        }

        // F13.1 D12: the debug panel or the HUD (side panel and its parts) catch the pointer; position with the origin bottom-left.
        private bool OverPanel(Vector2 position) => OverDebugPanel(position) || (_hud != null && _hud.IsOverHud(position));

        private bool OverDebugPanel(Vector2 position) => _panel.Contains(position) || _inspector.Contains(position);

        // F13: the console window opens right of the HUD's side panel (which would cover its left part) and fits the screen.
        private void PlaceConsole(bool open)
        {
            if (!open || _quantumConsole == null)
            {
                return;
            }

            if (_consoleWindow == null)
            {
                System.Reflection.FieldInfo field = typeof(QFSW.QC.QuantumConsole).GetField("_containerRect",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                _consoleWindow = field?.GetValue(_quantumConsole) as RectTransform;
                if (_consoleWindow == null)
                {
                    return;
                }

                _consoleMargin = _consoleWindow.anchoredPosition.x;
                _consoleWidth = _consoleWindow.sizeDelta.x;
            }

            Canvas canvas = _consoleWindow.GetComponentInParent<Canvas>();
            float scale = canvas != null && canvas.rootCanvas.scaleFactor > 0f ? canvas.rootCanvas.scaleFactor : 1f;
            float left = _consoleMargin + (HudPanelRight() / scale);
            float width = Mathf.Max(200f, Mathf.Min(_consoleWidth, (Screen.width / scale) - left - _consoleMargin));
            Vector2 at = _consoleWindow.anchoredPosition;
            if (!Mathf.Approximately(at.x, left) || !Mathf.Approximately(_consoleWindow.sizeDelta.x, width))
            {
                _consoleWindow.anchoredPosition = new Vector2(left, at.y);
                _consoleWindow.sizeDelta = new Vector2(width, _consoleWindow.sizeDelta.y);
            }
        }

        private float HudPanelRight() => _hud != null ? _hud.Root.Gate.PanelRight : 0f;

        // The developer console covers the left of the screen: while it is open the panel moves to the right edge.
        // QuantumConsole.Instance is only set in singleton mode, so the console is found once and kept.
        private bool ConsoleOpen()
        {
            if (_quantumConsole == null && Time.frameCount >= _nextConsoleSearch)
            {
                _nextConsoleSearch = Time.frameCount + 60;
                _quantumConsole = FindAnyObjectByType<QFSW.QC.QuantumConsole>(FindObjectsInactive.Include);
            }

            return _quantumConsole != null && _quantumConsole.IsActive;
        }

        private QFSW.QC.QuantumConsole _quantumConsole;
        private RectTransform _consoleWindow;
        private float _consoleMargin;
        private float _consoleWidth;
        private Populous.Presentation.Navigation.NavDebugOverlay _navOverlay;
        private Populous.Presentation.Diagnostics.AiDebugOverlay _aiOverlay;
        private int _nextConsoleSearch;

        private void OnGUI()
        {
            if (!string.IsNullOrEmpty(_buildInput?.Text))
            {
                // F9.6 (D18): the plan and the first reason it fails, by the pointer (GUI y goes down).
                Vector2 at = _buildInput.Pointer;
                GUI.Label(new Rect(at.x + 24f, Screen.height - at.y - 8f, 360f, 24f), _buildInput.Text);
            }

            _panel.Draw();
            // T1: the spell panel and a cast hint by the pointer.
            DrawHud();
        }

        private void DrawHud()
        {
            string hint = _spellInput?.HintAt(Time.unscaledTimeAsDouble);
            if (hint != null)
            {
                Vector2 at = _spellInput.HintPointer;
                GUI.Label(new Rect(at.x + 24f, Screen.height - at.y + 8f, 360f, 24f), hint);
            }

            // F9 review: the pointer over the popups and the panel (it is drawn last).
            _cursor?.DrawGui();
            _spellCursor?.DrawGui();
        }
    }
}
