using System;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Input.Players;
using Populous.Simulation;
using Populous.Simulation.Buildings;
using Populous.Simulation.Commands;
using Populous.Simulation.Commands.Orders;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Orders;

namespace Populous.Input.Buildings
{
    /// <summary>
    /// The temporary build mode until the F13 panel (plan F9.6, D17): <c>B</c> opens it, <c>1</c> … <c>8</c> pick the eight
    /// buildable kinds, <c>Space</c> (the original's key), the wheel or <c>R</c> turns the plan, a click places it and sends
    /// the selection to build it, then leaves the mode unless <c>Ctrl</c> is held (a refused spot sends nothing and stays),
    /// <c>Esc</c> leaves, a right click cancels an own plan under the pointer or else leaves. The preview asks the same
    /// <see cref="PlacementRules"/> as the command, on the view the player sees.
    /// </summary>
    public sealed class BuildModeController
    {
        /// <summary>The buildings of keys 1 … 8, in the original panel's order.</summary>
        public static readonly string[] KeyBuildings =
        {
            "hut", "tower", "temple", "spy-training", "warrior-training", "firewarrior-training", "boathouse", "balloon-hut",
        };

        /// <summary>The key of the guard post (D17).</summary>
        public const int GuardPostKey = 9;

        /// <summary>Keys from here on pick a building with no key of its own (a mod's, from the panel): key = base + definition index.</summary>
        public const int PanelKeyBase = 100;

        /// <summary>Name shown for the guard post.</summary>
        public const string GuardPostName = "guard-post";

        private static readonly FootprintCell[] GuardPostCells = { new FootprintCell(new CellCoord(0, 0), FootprintCellFlags.Body) };

        private readonly ICommandSink _sink;
        private readonly LocalPlayer _player;
        private readonly IWorldView _world;

        /// <summary>Build mode for <paramref name="player"/>, sending to <paramref name="sink"/>, reading <paramref name="world"/>.</summary>
        public BuildModeController(ICommandSink sink, LocalPlayer player, IWorldView world)
        {
            _sink = sink ?? throw new ArgumentNullException(nameof(sink));
            _player = player ?? throw new ArgumentNullException(nameof(player));
            _world = world ?? throw new ArgumentNullException(nameof(world));
            State = new BuildModeState(false, default, 0, 0);
        }

        /// <summary>The mode's state.</summary>
        public BuildModeState State { get; private set; }

        /// <summary>
        /// The local player's guard post markers, or null: a guard post placed on a free cell adds one, a click on a cell that
        /// has one removes it.
        /// </summary>
        public Populous.Presentation.Guard.GuardPostMarkers Markers { get; set; }

        /// <summary>True when the last <see cref="Place"/> removed a guard post marker instead of placing one (no sound).</summary>
        public bool RemovedPost { get; private set; }

        /// <summary>True while open.</summary>
        public bool IsActive => State.Active;

        /// <summary>Opens the mode with the last building picked (the hut the first time).</summary>
        public bool Open() => Pick(State.Key == 0 ? 1 : State.Key);

        /// <summary>Leaves the mode.</summary>
        public void Close() => State = new BuildModeState(false, State.Building, State.Key, State.Quarter);

        /// <summary>Picks key <paramref name="key"/> (1 … 8) and opens the mode; false when the match has no such building.</summary>
        public bool Pick(int key)
        {
            if (key == GuardPostKey)
            {
                State = new BuildModeState(true, default, key, State.Quarter);
                return true;
            }

            if (key >= PanelKeyBase && key - PanelKeyBase < _world.Definitions.BuildingCount)
            {
                State = new BuildModeState(true, DefinitionIndex.FromInt(key - PanelKeyBase), key, State.Quarter);
                return true;
            }

            if (key < 1 || key > KeyBuildings.Length || !_world.Definitions.TryFindBuilding(KeyBuildings[key - 1], out DefinitionIndex building))
            {
                return false;
            }

            State = new BuildModeState(true, building, key, State.Quarter);
            return true;
        }

        /// <summary>
        /// Picks building <paramref name="id"/> from the panel and opens the mode: its key when it has one (1 … 8), else
        /// <see cref="PanelKeyBase"/> + its definition index (a mod's building); false when the match has no such building.
        /// </summary>
        public bool PickBuilding(string id)
        {
            int key = Array.IndexOf(KeyBuildings, id) + 1;
            if (key > 0)
            {
                return Pick(key);
            }

            return _world.Definitions.TryFindBuilding(id, out DefinitionIndex building) && Pick(PanelKeyBase + building.Value);
        }

        /// <summary>The name shown for the picked plan (the guard post's, else the building's id).</summary>
        public string PlanName => State.IsGuardPost ? GuardPostName
            : State.Key >= 1 && State.Key <= KeyBuildings.Length ? KeyBuildings[State.Key - 1]
            : _world.Definitions.Building(State.Building).Id;

        /// <summary>Turns the plan by <paramref name="quarters"/> quarter turns.</summary>
        public void Turn(int quarters) => State = new BuildModeState(State.Active, State.Building, State.Key, State.Quarter + quarters);

        /// <summary>
        /// The anchor cell for a pointer on <paramref name="ground"/>: the footprint's middle under the pointer (an odd side
        /// centres on the cell under it, an even side on the nearest cell corner, like the original).
        /// </summary>
        public CellCoord AnchorAt(WorldCoord ground)
        {
            if (State.IsGuardPost)
            {
                return _world.Map.Metrics.CellOf(ground);
            }

            // The middle of the footprint's bounding box, from the anchor cell's centre (no allocation: the turned cells).
            ReadOnlySpan<FootprintCell> cells = Cells();
            int minX = 0, maxX = 0, minZ = 0, maxZ = 0;
            for (int i = 0; i < cells.Length; i++)
            {
                minX = Math.Min(minX, cells[i].Offset.X);
                maxX = Math.Max(maxX, cells[i].Offset.X);
                minZ = Math.Min(minZ, cells[i].Offset.Z);
                maxZ = Math.Max(maxZ, cells[i].Offset.Z);
            }

            int middleX = (minX + maxX) * (MapMetrics.UnitsPerCell / 2);
            int middleZ = (minZ + maxZ) * (MapMetrics.UnitsPerCell / 2);
            return _world.Map.Metrics.WrapCell(
                FloorCells(ground.UnitsX - middleX),
                FloorCells(ground.UnitsZ - middleZ));
        }

        /// <summary>The preview at <paramref name="ground"/>: the rules' answer and each cell's reason (footprint order).</summary>
        public PlacementResult Preview(WorldCoord ground, Span<PlacementReason> cellReasons, out CellCoord anchor)
        {
            anchor = AnchorAt(ground);
            if (State.IsGuardPost)
            {
                bool free = _world.Placement.IsFreeForPost(anchor) && (Markers == null || !Markers.Has(anchor));
                if (!free && cellReasons.Length > 0)
                {
                    cellReasons[0] = PlacementReason.Occupied;
                }

                return new PlacementResult(free ? PlacementReason.Ok : PlacementReason.Occupied, anchor);
            }

            return _world.Placement.Check(new PlacementQuery(State.Building, _player.Tribe, anchor, State.Quarter), cellReasons);
        }

        /// <summary>
        /// Sends a plan (or a guard post) at <paramref name="ground"/> when the preview allows it (the simulation checks the
        /// rules again); the selection gets the build order, appended with <paramref name="queue"/> (Ctrl). Without Ctrl the
        /// mode closes after a placement. A guard post also leaves its marker, selection or not, and a click on a cell that has
        /// a marker removes it and keeps the mode open (<see cref="RemovedPost"/>). False when nothing was sent (a refused
        /// spot: the mode stays open).
        /// </summary>
        public bool Place(WorldCoord ground, bool queue = false)
        {
            RemovedPost = false;
            if (IsActive && State.IsGuardPost && Markers != null && Markers.Remove(AnchorAt(ground)))
            {
                RemovedPost = true;
                return true;
            }

            if (!IsActive || !Preview(ground, default, out CellCoord anchor).Ok)
            {
                return false;
            }

            if (State.IsGuardPost)
            {
                Markers?.Add(anchor);
            }

            OrderFlags chain = queue ? OrderFlags.Queue : OrderFlags.None;
            bool sent = State.IsGuardPost
                // The selection guards the cell; Ctrl appends (two or more chained posts make a patrol).
                ? _sink.Submit(GuardCommand.ForSelection(anchor, OrderFlags.KeepSelection | chain), _player.Origin)
                : _sink.Submit(PlacePlanCommand.WithSelection(State.Building, anchor, State.Quarter, chain), _player.Origin);
            // A post's marker stands whether or not anyone takes the order (the original sends the action either way).
            bool placed = sent || State.IsGuardPost;
            if (placed && !queue)
            {
                Close();
            }

            return placed;
        }

        /// <summary>A right click at <paramref name="ground"/>: cancels an own plan there (true), else leaves the mode (false).</summary>
        public bool CancelOrLeave(WorldCoord ground)
        {
            CellCoord cell = _world.Map.Metrics.CellOf(ground);
            if (_world.Footprints.TryGetBuilding(cell, out int slot))
            {
                ref readonly BuildingData building = ref _world.Entities.Buildings.Read(slot);
                if (building.Owner == _player.Tribe && building.Phase == BuildingPhase.Plan)
                {
                    _sink.Submit(new CancelPlanCommand(_world.Entities.Buildings.IdAt(slot)), _player.Origin);
                    return true;
                }
            }

            Close();
            return false;
        }

        /// <summary>The footprint cells of the current pick (the preview's quads).</summary>
        public ReadOnlySpan<FootprintCell> Cells() =>
            State.IsGuardPost ? GuardPostCells : _world.Definitions.Building(State.Building).Footprint.Cells(State.Quarter);

        private static int FloorCells(int units) => units >= 0 ? units / MapMetrics.UnitsPerCell : -((-units + MapMetrics.UnitsPerCell - 1) / MapMetrics.UnitsPerCell);
    }
}
