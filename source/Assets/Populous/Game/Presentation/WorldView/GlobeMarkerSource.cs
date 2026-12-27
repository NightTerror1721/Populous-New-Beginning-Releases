using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Buildings;
using Populous.Simulation.Combat;
using Populous.Simulation.Entities;
using Populous.Simulation.Spells;
using Populous.Simulation.Terrain;
using Populous.Simulation.Definitions;
using Populous.Simulation.Visibility;
using Unity.Collections;
using UnityEngine;
using EntityId = Populous.Core.Identity.EntityId;

namespace Populous.Presentation.WorldView
{
    /// <summary>
    /// What the World View shows on the globe, gathered once per world update: people as their model's shape in the tribe's
    /// colour (another tribe's spies as braves, the local tribe's blinking); built buildings, vehicles and worship heads as the
    /// original's icons (<see cref="GlobeIcons"/>: huts by the local tribe's occupants, drum towers by occupant), each
    /// building's body cells in its tribe's colour (<see cref="Footprint"/>); trees; reincarnation site pillars as rings in
    /// their tribe's colour; fights as the blinking crossed swords; on the surface the local tribe's manned drum towers' sight
    /// discs and their last occupant's range ring (0x500 units [P]), other tribes' manned towers as 2-cell discs, and the armed
    /// spell's range ring around the shaman. Another tribe's things show on the cells the local tribe has explored (the fog of
    /// war; all of them without it) unless <see cref="ShowHiddenPeople"/> / <see cref="ShowHiddenBuildings"/>. People inside a
    /// building or a vehicle, the dead (corpse and soul) and another tribe's invisible people are not shown. 0 B once the
    /// arrays are big enough.
    /// </summary>
    public sealed class GlobeMarkerSource : IDisposable
    {
        /// <summary>Most surface circles (the shader's array).</summary>
        public const int MaxCircles = 64;

        /// <summary>The occupant's range ring, world units (0x500).</summary>
        public const int OccupantRangeUnits = 0x500;

        /// <summary>Another tribe's tower disc, world units (0x400).</summary>
        public const int EnemyTowerUnits = 0x400;

        /// <summary>The sight disc of an own empty drum tower, cells.</summary>
        public const int EmptyTowerCells = 2;

        private NativeArray<GlobeMarker> _markers;
        private GlobeMarker[] _staged = new GlobeMarker[1024]; // filled in managed memory (fast in the editor too), copied once
        private int[] _things = new int[1024];                  // slot + 1 (units), −(slot + 1) (buildings), 0 (none)
        private readonly GlobeCircle[] _circles = new GlobeCircle[MaxCircles];
        private byte[] _footprint = Array.Empty<byte>();
        private ulong _footprintKey;
        private bool _footprintStale = true;
        private GlobeShape[] _shapes = Array.Empty<GlobeShape>();
        private UnitRole[] _roles = Array.Empty<UnitRole>();
        private SceneryKind[] _scenery = Array.Empty<SceneryKind>();
        private int[] _buildingIcons = Array.Empty<int>();
        private int[][] _hutIcons = Array.Empty<int[]>();
        private bool[] _towers = Array.Empty<bool>();
        private Vector3[] _bodyBoxes = Array.Empty<Vector3>(); // per building type × heading quarter: body box centre x, z and fit
        private bool[] _balloons = Array.Empty<bool>();
        private static readonly int[] BoatIcons = IconsOf("boat-");
        private static readonly int[] BalloonIcons = IconsOf("balloon-");
        private static readonly int TotemIcon = GlobeIcons.IndexOf("totem-pole");
        private static readonly int ObeliskIcon = GlobeIcons.IndexOf("obelisk");
        private static readonly int StoneHeadIcon = GlobeIcons.IndexOf("stone-head");
        private readonly int[] _towerIcons = new int[8];
        private IWorldView _view;
        private TribeId _local;
        private float _rawPerCell;
        private float _cellsPerRaw;

        private enum SceneryKind : byte
        {
            None,
            Tree,
            Pillar,
            TotemPole,
            Obelisk,
            StoneHead,
        }

        /// <summary>A source with room for 1,024 markers (it grows).</summary>
        public GlobeMarkerSource()
        {
            _markers = new NativeArray<GlobeMarker>(1024, Allocator.Persistent);
        }

        /// <summary>The markers of the last <see cref="Collect"/>; the first <see cref="Count"/> are valid.</summary>
        public NativeArray<GlobeMarker> Markers => _markers;

        /// <summary>The markers of the last <see cref="Collect"/> (managed copy of <see cref="Markers"/>).</summary>
        public ReadOnlySpan<GlobeMarker> List => new ReadOnlySpan<GlobeMarker>(_staged, 0, Count);

        /// <summary>The thing of marker <paramref name="index"/> now (none for trees or a thing gone since).</summary>
        public EntityId EntityAt(int index)
        {
            if (_view == null || (uint)index >= (uint)Count || _things[index] == 0)
            {
                return default;
            }

            int code = _things[index];
            if (code > 0)
            {
                EntityPoolView<UnitData> units = _view.Entities.Units;
                return units.IsAliveSlot(code - 1) ? units.IdAt(code - 1) : default;
            }

            EntityPoolView<BuildingData> buildings = _view.Entities.Buildings;
            return buildings.IsAliveSlot(-code - 1) ? buildings.IdAt(-code - 1) : default;
        }

        /// <summary>True when marker <paramref name="index"/> stands for a person or a building.</summary>
        public bool HasThing(int index) => (uint)index < (uint)Count && _things[index] != 0;

        /// <summary>Markers gathered.</summary>
        public int Count { get; private set; }

        /// <summary>The surface circles of the last <see cref="Collect"/>.</summary>
        public ReadOnlySpan<GlobeCircle> Circles => new ReadOnlySpan<GlobeCircle>(_circles, 0, CircleCount);

        /// <summary>Circles gathered.</summary>
        public int CircleCount { get; private set; }

        /// <summary>
        /// One byte a cell (row = z): 0 none, else 1 + the colour index (<see cref="GlobeMarker"/>) of the shown building whose
        /// body covers it.
        /// </summary>
        public ReadOnlySpan<byte> Footprint => _footprint;

        /// <summary>True when the last <see cref="Collect"/> changed <see cref="Footprint"/>.</summary>
        public bool FootprintChanged { get; private set; }

        /// <summary>Shows another tribe's people everywhere.</summary>
        public bool ShowHiddenPeople { get; set; }

        /// <summary>Shows another tribe's buildings, and the scenery of the cells not explored, everywhere.</summary>
        public bool ShowHiddenBuildings { get; set; }

        /// <summary>Shows trees.</summary>
        public bool ShowTrees { get; set; } = true;

        /// <summary>
        /// The HUD messages: each alert with a place (a kind kept on zoom: battle, spell, worship, preach, shots) is painted as
        /// growing rings (the original's alert effect, internal model 12: rings r 3, 3, 2), in its tribe's colour. Null: none.
        /// </summary>
        public Populous.Simulation.Messages.MessageQueue Alerts { get; set; }

        /// <summary>Radius of an alert's rings, cells.</summary>
        public const float AlertCells = 3f;

        /// <summary>When the alerts came (E7): a new one adds one ring growing to twice <see cref="AlertCells"/>. Null: none.</summary>
        public Populous.Simulation.Messages.MessageArrivals Arrivals { get; set; }

        /// <summary>The last <see cref="Collect"/> drew an arrival ring: collect every frame until it ends.</summary>
        public bool Pulsing { get; private set; }

        /// <summary>Watches <paramref name="view"/> for the player of <paramref name="local"/>.</summary>
        public void Bind(IWorldView view, TribeId local)
        {
            _view = view;
            _local = local;
            Count = 0;
            CircleCount = 0;
            if (view == null)
            {
                return;
            }

            MapMetrics metrics = view.Map.Metrics;
            _rawPerCell = MapMetrics.UnitsPerCell * WorldCoord.SubUnitsPerUnit;
            _cellsPerRaw = 1f / _rawPerCell;
            _footprintStale = true;
            if (_footprint.Length != metrics.CellCount)
            {
                _footprint = new byte[metrics.CellCount];
            }

            MatchDefinitions definitions = view.Definitions;
            _shapes = new GlobeShape[definitions.UnitCount];
            _roles = new UnitRole[definitions.UnitCount];
            for (int i = 0; i < _shapes.Length; i++)
            {
                _roles[i] = definitions.Unit(DefinitionIndex.FromInt(i)).Role;
                _shapes[i] = ShapeOf(_roles[i]);
            }

            _scenery = new SceneryKind[definitions.SceneryCount];
            for (int i = 0; i < _scenery.Length; i++)
            {
                ref readonly SceneryStats stats = ref definitions.Scenery(DefinitionIndex.FromInt(i));
                _scenery[i] = KindOf(stats.Id, stats.Roles);
            }

            _buildingIcons = new int[definitions.BuildingCount];
            _hutIcons = new int[definitions.BuildingCount][];
            _towers = new bool[definitions.BuildingCount];
            _bodyBoxes = new Vector3[definitions.BuildingCount * 4];
            for (int i = 0; i < _buildingIcons.Length; i++)
            {
                ref readonly BuildingStats stats = ref definitions.Building(DefinitionIndex.FromInt(i));
                for (int quarter = 0; quarter < 4; quarter++)
                {
                    BodyBox(stats.Footprint.Cells(quarter), out float bx, out float bz, out int side);
                    _bodyBoxes[(i * 4) + quarter] = new Vector3(bx, bz, side);
                }

                _towers[i] = stats.Has(BuildingRoles.Garrison);
                _buildingIcons[i] = IconOfBuilding(stats.Id);
                _hutIcons[i] = HutIcons(stats.Id);
            }

            _balloons = new bool[definitions.VehicleCount];
            for (int i = 0; i < _balloons.Length; i++)
            {
                _balloons[i] = definitions.Vehicle(DefinitionIndex.FromInt(i)).Id == "balloon";
            }

            _towerIcons[(int)GlobeShape.Brave] = GlobeIcons.IndexOf("tower-brave");
            _towerIcons[(int)GlobeShape.Warrior] = GlobeIcons.IndexOf("tower-warrior");
            _towerIcons[(int)GlobeShape.Preacher] = GlobeIcons.IndexOf("tower-preacher");
            _towerIcons[(int)GlobeShape.Spy] = GlobeIcons.IndexOf("tower-spy");
            _towerIcons[(int)GlobeShape.Firewarrior] = GlobeIcons.IndexOf("tower-firewarrior");
            _towerIcons[(int)GlobeShape.Shaman] = GlobeIcons.IndexOf("tower-shaman");
            _towerIcons[(int)GlobeShape.Angel] = GlobeIcons.IndexOf("tower");
        }

        /// <summary>The shape of a person of <paramref name="role"/>.</summary>
        public static GlobeShape ShapeOf(UnitRole role)
        {
            switch (role)
            {
                case UnitRole.Warrior: return GlobeShape.Warrior;
                case UnitRole.Preacher: return GlobeShape.Preacher;
                case UnitRole.Spy: return GlobeShape.Spy;
                case UnitRole.Firewarrior: return GlobeShape.Firewarrior;
                case UnitRole.Shaman: return GlobeShape.Shaman;
                case UnitRole.AngelOfDeath: return GlobeShape.Angel;
                default: return GlobeShape.Brave;
            }
        }

        /// <summary>The icon of a built building of definition <paramref name="id"/> (the original's model switch; others: "building").</summary>
        public static int IconOfBuilding(string id)
        {
            switch (id)
            {
                case "hut": return GlobeIcons.IndexOf("hut-0");
                case "hut-2": return GlobeIcons.IndexOf("hut-2-0");
                case "hut-3": return GlobeIcons.IndexOf("hut-3-0");
                case "tower": return GlobeIcons.IndexOf("tower");
                case "temple":
                case "spy-training":
                case "warrior-training":
                case "firewarrior-training":
                case "boathouse":
                case "balloon-hut":
                case "guard-post":
                case "vault-of-knowledge":
                case "prison":
                    return GlobeIcons.IndexOf(id);
                default:
                    return GlobeIcons.IndexOf("building");
            }
        }

        /// <summary>True when the local tribe sees <paramref name="cell"/>'s things of other tribes (explored: the fog of war).</summary>
        public bool IsVisible(CellCoord cell) => _view != null && _view.Exploration.IsExplored(_local, cell);

        /// <summary>
        /// Gathers the markers and circles; <paramref name="armedSpell"/> (−1 none) draws its range ring around the local shaman.
        /// </summary>
        public void Collect(int armedSpell)
        {
            Count = 0;
            CircleCount = 0;
            Pulsing = false;
            if (_view == null)
            {
                return;
            }

            IWorldView view = _view;
            MapMetrics metrics = view.Map.Metrics;
            var sampler = new TerrainSampler(view.Map);
            IVisibilityView seen = view.Visibility;

            if (armedSpell >= 0 && !_local.IsNeutral && SpellRange.TryOf(view, _local, armedSpell, out WorldCoord shaman, out int range) && range > 0)
            {
                AddCircle(shaman, range / (float)MapMetrics.UnitsPerCell, GlobeCircleStyle.Blink, _local.Index);
            }

            Alert();
            Towers(view, metrics, sampler, seen);

            // Buildings: the icon of the built ones, every shown one's body cells in its tribe's colour.
            EntityPoolView<BuildingData> buildings = view.Entities.Buildings;
            ulong key = 14695981039346656037UL; // FNV-1a over the shown buildings: the footprint is redrawn only when they change
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (!buildings.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly BuildingData b = ref buildings.Read(slot);
                if (Shown(view, metrics, seen, b))
                {
                    AddBuilding(view, metrics, in b, slot, ref key);
                }
            }

            MemoryRecords<BuildingData> known = ShowHiddenBuildings ? null : seen.RememberedBuildings(_local);
            for (int slot = 0; known != null && slot < known.HighWater; slot++)
            {
                if (!known.IdAt(slot).IsNone)
                {
                    AddBuilding(view, metrics, in known.At(slot), -1, ref key);
                }
            }

            FootprintChanged = _footprintStale || key != _footprintKey;
            if (FootprintChanged)
            {
                _footprintStale = false;
                _footprintKey = key;
                DrawFootprints(view, metrics, seen);
            }

            // Scenery: trees, reincarnation site pillars, worship heads.
            EntityPoolView<SceneryData> scenery = view.Entities.Scenery;
            for (int slot = 0; slot < scenery.HighWater; slot++)
            {
                if (!scenery.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly SceneryData s = ref scenery.Read(slot);
                if (s.Owner == _local || ShowHiddenBuildings || Seen(seen, metrics, s.Transform.Position))
                {
                    AddScenery(in s); // What is not the local tribe's shows on explored cells only
                }
            }

            MemoryRecords<SceneryData> knownScenery = ShowHiddenBuildings ? null : seen.RememberedScenery(_local);
            for (int slot = 0; knownScenery != null && slot < knownScenery.HighWater; slot++)
            {
                if (!knownScenery.IdAt(slot).IsNone)
                {
                    AddScenery(in knownScenery.At(slot));
                }
            }

            // Vehicles: a boat or a balloon in the tribe's colours (the original: on cells the globe shows).
            EntityPoolView<VehicleData> vehicles = view.Entities.Vehicles;
            for (int slot = 0; slot < vehicles.HighWater; slot++)
            {
                if (!vehicles.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly VehicleData v = ref vehicles.Read(slot);
                if (v.Owner.IsNeutral || (v.Owner != _local && !ShowHiddenPeople && !Seen(seen, metrics, v.Transform.Position)))
                {
                    continue;
                }

                int type = v.Definition.Value;
                bool balloon = (uint)type < (uint)_balloons.Length && _balloons[type];
                int icon = (balloon ? BalloonIcons : BoatIcons)[v.Owner.Index & 7];
                if (icon < 0)
                {
                    continue;
                }

                Put(v.Transform.Position, GlobeShape.Icon, v.Owner.Index, v.Owner == _local ? GlobeMarkerFlags.Own : GlobeMarkerFlags.None, 0, icon);
            }

            EntityPoolView<UnitData> units = view.Entities.Units;
            const uint invisible = 1u << (int)Populous.Simulation.Statuses.StatusModifierKind.HiddenFromOthers;
            GlobeShape[] shapes = _shapes;
            for (int slot = 0; slot < units.HighWater; slot++)
            {
                if (!units.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly UnitData u = ref units.Read(slot);
                int type = u.Definition.Value;
                GlobeShape shape = (uint)type < (uint)shapes.Length ? shapes[type] : GlobeShape.Brave;
                int id = slot + 1;
                if (u.Inside.Kind != EntityKind.None)
                {
                    continue;
                }

                if (u.Life != Populous.Simulation.Units.UnitLife.Alive)
                {
                    continue;
                }

                if (u.Owner.IsNeutral)
                {
                    if (!ShowHiddenPeople && !Seen(seen, metrics, u.Transform.Position))
                    {
                        continue; // wild people under the fog, as on the scanner (F13.12)
                    }

                    Put(u.Transform.Position, GlobeShape.Brave, GlobeMarker.WildColour, GlobeMarkerFlags.None, id);
                    continue;
                }

                bool own = u.Owner == _local;
                if (!own && !ShowHiddenPeople && !Seen(seen, metrics, u.Transform.Position))
                {
                    continue;
                }

                if (!own && (u.Statuses.Mask & invisible) != 0 && !_local.IsNeutral)
                {
                    continue; // another tribe's invisible person
                }

                GlobeMarkerFlags flags = own ? GlobeMarkerFlags.Own : GlobeMarkerFlags.None;
                if (shape == GlobeShape.Spy)
                {
                    if (own)
                    {
                        flags |= GlobeMarkerFlags.Blink;
                    }
                    else
                    {
                        shape = GlobeShape.Brave; // the disguise
                    }
                }

                Put(u.Transform.Position, shape, u.Owner.Index, flags, id);
            }

            // Fights: the crossed swords, blinking (internal model 8).
            int swords = GlobeIcons.Fight;
            IFightStoreView fights = view.Fights;
            for (int f = 0; f < fights.Capacity; f++)
            {
                ref readonly Fight fight = ref fights.Get(f);
                if (fight.Active && swords >= 0 && (ShowHiddenPeople || Seen(seen, metrics, fight.Centre)))
                {
                    Put(fight.Centre, GlobeShape.Icon, GlobeMarker.NeutralColour, GlobeMarkerFlags.Blink, 0, swords);
                }
            }

            if (_markers.Length < Count)
            {
                _markers.Dispose();
                _markers = new NativeArray<GlobeMarker>(_staged.Length, Allocator.Persistent);
            }

            NativeArray<GlobeMarker>.Copy(_staged, _markers, Count);
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            if (_markers.IsCreated)
            {
                _markers.Dispose();
            }
        }

        // The hot path (every person): no forwarding call, editor Mono does not inline.
        private void Put(WorldCoord p, GlobeShape shape, int colour, GlobeMarkerFlags flags, int thing, int icon = 0)
        {
            if (Count == _staged.Length)
            {
                Array.Resize(ref _staged, _staged.Length * 2);
                Array.Resize(ref _things, _staged.Length);
            }

            _staged[Count] = new GlobeMarker(p.RawX * _cellsPerRaw, p.RawZ * _cellsPerRaw, shape, colour, flags, icon);
            _things[Count] = thing;
            Count++;
        }

        private void Put(Vector2 cells, GlobeShape shape, int colour, GlobeMarkerFlags flags, int thing, int icon, int fit = 0)
        {
            if (Count == _staged.Length)
            {
                Array.Resize(ref _staged, _staged.Length * 2);
                Array.Resize(ref _things, _staged.Length);
            }

            _staged[Count] = new GlobeMarker(cells.x, cells.y, shape, colour, flags, icon, fit);
            _things[Count] = thing;
            Count++;
        }

        /// <summary>
        /// The box of a footprint's body cells: its centre from the anchor cell's corner (cells) and its short side (the icon's
        /// box), 0 when it has no body.
        /// </summary>
        public static void BodyBox(ReadOnlySpan<FootprintCell> cells, out float centreX, out float centreZ, out int side)
        {
            int minX = int.MaxValue, minZ = int.MaxValue, maxX = int.MinValue, maxZ = int.MinValue;
            for (int i = 0; i < cells.Length; i++)
            {
                if ((cells[i].Flags & FootprintCellFlags.Body) == 0)
                {
                    continue;
                }

                CellCoord o = cells[i].Offset;
                minX = Math.Min(minX, o.X);
                maxX = Math.Max(maxX, o.X);
                minZ = Math.Min(minZ, o.Z);
                maxZ = Math.Max(maxZ, o.Z);
            }

            if (minX > maxX)
            {
                centreX = centreZ = 0.5f;
                side = 0;
                return;
            }

            centreX = (minX + maxX + 1) * 0.5f;
            centreZ = (minZ + maxZ + 1) * 0.5f;
            side = Math.Min(maxX - minX, maxZ - minZ) + 1;
        }

        private void AddScenery(in SceneryData s)
        {
            int type = s.Definition.Value;
            SceneryKind kind = (uint)type < (uint)_scenery.Length ? _scenery[type] : SceneryKind.None;
            switch (kind)
            {
                case SceneryKind.Tree:
                    if (ShowTrees)
                    {
                        Put(s.Transform.Position, GlobeShape.Tree, GlobeMarker.TreeColour, GlobeMarkerFlags.None, 0);
                    }

                    break;
                case SceneryKind.Pillar:
                    // The site's rings in the owner's colour.
                    Put(s.Transform.Position, GlobeShape.Pillar, s.Owner.IsNeutral ? GlobeMarker.NeutralColour : s.Owner.Index,
                        s.Owner == _local ? GlobeMarkerFlags.Own : GlobeMarkerFlags.None, 0);
                    break;
                case SceneryKind.TotemPole:
                    PutIcon(s.Transform.Position, TotemIcon);
                    break;
                case SceneryKind.Obelisk:
                    PutIcon(s.Transform.Position, ObeliskIcon);
                    break;
                case SceneryKind.StoneHead:
                    PutIcon(s.Transform.Position, StoneHeadIcon);
                    break;
            }
        }

        // A shown building's icon and its part of the footprint's key; slot −1: one remembered out of sight (its icon is no target).
        private void AddBuilding(IWorldView view, in MapMetrics metrics, in BuildingData b, int slot, ref ulong key)
        {
            bool own = b.Owner == _local;
            int colour = b.Owner.IsNeutral ? GlobeMarker.NeutralColour : b.Owner.Index;
            key = (key ^ (ulong)(uint)((slot >= 0 ? slot : 1 << 23) | ((int)b.Phase << 24))) * 1099511628211UL;
            key = (key ^ (ulong)(uint)b.Transform.Position.RawX) * 1099511628211UL;
            key = (key ^ (ulong)(uint)b.Transform.Position.RawZ) * 1099511628211UL;
            key = (key ^ (ulong)(uint)((FootprintStats.QuarterOf(b.Transform.Heading) << 24) | (b.Definition.Value << 8) | colour)) * 1099511628211UL;
            int icon = b.Phase == BuildingPhase.Active ? BuildingIcon(view, slot, b, own) : -1; // plans and unfinished: the area only
            if (icon >= 0)
            {
                // The icon in the middle of the footprint's box, as large as the box's short side.
                Vector3 box = _bodyBoxes[(b.Definition.Value * 4) + FootprintStats.QuarterOf(b.Transform.Heading)];
                CellCoord anchor = view.Footprints.AnchorOf(b.Transform.Position);
                var at = new Vector2(Mathf.Repeat(anchor.X + box.x, metrics.CellsPerSide), Mathf.Repeat(anchor.Z + box.y, metrics.CellsPerSide));
                Put(at, GlobeShape.Icon, colour, own ? GlobeMarkerFlags.Own : GlobeMarkerFlags.None, slot >= 0 ? -(slot + 1) : 0, icon, (int)box.z);
            }
        }

        // A building on the globe: built or rising where the local tribe sees it (own or explored); a plan only when the
        // local tribe's or an ally's.
        private bool Shown(IWorldView view, in MapMetrics metrics, IVisibilityView seen, in BuildingData b)
        {
            switch (b.Phase)
            {
                case BuildingPhase.Active:
                case BuildingPhase.Construction:
                    return b.Owner == _local || ShowHiddenBuildings || Seen(seen, metrics, b.Transform.Position);
                case BuildingPhase.Plan:
                    return b.Owner == _local || (!b.Owner.IsNeutral && !_local.IsNeutral && view.Relations.IsAllied(_local, b.Owner));
                default:
                    return false;
            }
        }

        // Every shown building's body cells (FootprintMap.CellsOf at its anchor, wrapped) as 1 + its colour.
        private void DrawFootprints(IWorldView view, in MapMetrics metrics, IVisibilityView seen)
        {
            Array.Clear(_footprint, 0, _footprint.Length);
            EntityPoolView<BuildingData> buildings = view.Entities.Buildings;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (!buildings.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly BuildingData b = ref buildings.Read(slot);
                if (!Shown(view, metrics, seen, b))
                {
                    continue;
                }

                DrawFootprint(view, metrics, in b);
            }

            MemoryRecords<BuildingData> known = ShowHiddenBuildings ? null : seen.RememberedBuildings(_local);
            for (int slot = 0; known != null && slot < known.HighWater; slot++)
            {
                if (!known.IdAt(slot).IsNone)
                {
                    DrawFootprint(view, metrics, in known.At(slot));
                }
            }
        }

        private void DrawFootprint(IWorldView view, in MapMetrics metrics, in BuildingData b)
        {
            byte value = (byte)((b.Owner.IsNeutral ? GlobeMarker.NeutralColour : b.Owner.Index) + 1);
            CellCoord anchor = view.Footprints.AnchorOf(b.Transform.Position);
            ReadOnlySpan<FootprintCell> cells = FootprintMap.CellsOf(view.Definitions, b);
            for (int i = 0; i < cells.Length; i++)
            {
                if ((cells[i].Flags & FootprintCellFlags.Body) != 0)
                {
                    CellCoord at = metrics.WrapCell(anchor.X + cells[i].Offset.X, anchor.Z + cells[i].Offset.Z);
                    _footprint[metrics.CellIndex(at)] = value;
                }
            }
        }

        private static int[] IconsOf(string prefix)
        {
            var icons = new int[8];
            for (int i = 0; i < icons.Length; i++)
            {
                icons[i] = GlobeIcons.IndexOf(prefix + i);
            }

            return icons;
        }

        private void PutIcon(WorldCoord p, int icon)
        {
            if (icon >= 0)
            {
                Put(p, GlobeShape.Icon, GlobeMarker.NeutralColour, GlobeMarkerFlags.None, 0, icon);
            }
        }

        // The icon of a built building: huts by the local tribe's occupants, drum towers by their last occupant.
        private int BuildingIcon(IWorldView view, int slot, in BuildingData b, bool own)
        {
            int type = b.Definition.Value;
            if ((uint)type >= (uint)_buildingIcons.Length)
            {
                return GlobeIcons.IndexOf("building");
            }

            int[] hut = _hutIcons[type];
            if (hut != null)
            {
                int inside = own ? view.Rosters.Of(slot, RosterKind.Occupants).Length : 0;
                return HutIcon(hut, inside);
            }

            if (_towers[type] && slot >= 0)
            {
                ReadOnlySpan<EntityId> occupants = view.Rosters.Of(slot, RosterKind.Occupants);
                if (occupants.Length > 0 && view.Entities.Units.TryRead(occupants[occupants.Length - 1], out int unit))
                {
                    int role = view.Entities.Units.Read(unit).Definition.Value;
                    GlobeShape shape = (uint)role < (uint)_shapes.Length ? _shapes[role] : GlobeShape.Brave;
                    int icon = _towerIcons[(int)shape];
                    if (icon >= 0)
                    {
                        return icon;
                    }
                }
            }

            return _buildingIcons[type];
        }

        /// <summary>The icon of a hut with <paramref name="inside"/> occupants (the last icon when fuller).</summary>
        public static int HutIcon(int[] icons, int inside) => icons[Math.Max(0, Math.Min(inside, icons.Length - 1))];

        /// <summary>A hut type's icons, one per occupant count from 0 (by name: the sorted list does not keep them together); null for other buildings.</summary>
        public static int[] HutIcons(string id)
        {
            int n = 0;
            while (GlobeIcons.IndexOf(id + "-" + n) >= 0)
            {
                n++;
            }

            if (n == 0)
            {
                return null;
            }

            var icons = new int[n];
            for (int i = 0; i < n; i++)
            {
                icons[i] = GlobeIcons.IndexOf(id + "-" + i);
            }

            return icons;
        }

        private static SceneryKind KindOf(string id, SceneryRoles roles)
        {
            if ((roles & SceneryRoles.Tree) != 0)
            {
                return SceneryKind.Tree;
            }

            switch (id)
            {
                case "pillar": return SceneryKind.Pillar;
                case "totem-pole": return SceneryKind.TotemPole;
                case "obelisk":
                case "gargoyle":
                    return SceneryKind.Obelisk;
                case "stone-head": return SceneryKind.StoneHead;
                default: return SceneryKind.None; // the permanent heads (146, 147): no icon in the original
            }
        }

        /// <summary>The arrival ring's radius at <paramref name="permille"/> of its run, cells: from the alert's to twice it.</summary>
        public static float ArrivalRadius(int permille) => AlertCells * (1f + (Math.Max(0, Math.Min(1000, permille)) / 1000f));

        private void Alert()
        {
            Populous.Simulation.Messages.MessageQueue queue = Alerts;
            for (int i = 0; queue != null && i < queue.Count; i++)
            {
                Populous.Simulation.Messages.Message m = queue[i];
                if (Populous.Simulation.Messages.MessageArrivals.Located(queue, m))
                {
                    int colour = m.Tribe.IsNeutral ? -1 : m.Tribe.Index;
                    AddCircle(m.Location, AlertCells, GlobeCircleStyle.Pulse, colour);
                    int arrival = Arrivals != null && Arrivals.Any ? Arrivals.Progress(m.Serial) : -1;
                    if (arrival >= 0)
                    {
                        AddCircle(m.Location, ArrivalRadius(arrival), GlobeCircleStyle.Ring, colour); // E7: one ring out to twice as wide
                        Pulsing = true;
                    }
                }
            }
        }

        private void AddCircle(WorldCoord centre, float radiusCells, GlobeCircleStyle style, int colour)
        {
            if (CircleCount == MaxCircles || radiusCells <= 0f)
            {
                return;
            }

            _circles[CircleCount++] = new GlobeCircle
            {
                Centre = new Vector2(centre.RawX / _rawPerCell, centre.RawZ / _rawPerCell),
                Radius = radiusCells,
                Style = style,
                Colour = colour,
            };
        }

        // The local tribe is shown other tribes' things there now (in the original: on explored cells).
        private bool Seen(IVisibilityView seen, in MapMetrics metrics, WorldCoord p) => seen.Shows(_local, metrics.CellOf(p));

        // The local tribe's manned drum towers' sight discs and range rings, other tribes' manned towers as discs on explored
        // cells.
        private void Towers(IWorldView view, in MapMetrics metrics, TerrainSampler sampler, IVisibilityView seen)
        {
            EntityPoolView<BuildingData> buildings = view.Entities.Buildings;
            for (int slot = 0; slot < buildings.HighWater && CircleCount < MaxCircles; slot++)
            {
                if (!buildings.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly BuildingData b = ref buildings.Read(slot);
                int type = b.Definition.Value;
                if (b.Phase != BuildingPhase.Active || (uint)type >= (uint)_towers.Length || !_towers[type])
                {
                    continue;
                }

                int r = TowerSight.RadiusOf(view, slot, sampler);
                if (b.Owner == _local)
                {
                    // the sight disc (an empty tower: 2 cells); the ring of the first occupant's reach, only for a preacher
                    // (0x500) or a firewarrior (its shot reach at the tower's height).
                    AddCircle(b.Transform.Position, r > 0 ? r : EmptyTowerCells, GlobeCircleStyle.Disc, b.Owner.Index);
                    float ring = OccupantRingCells(view, slot);
                    if (ring > 0f)
                    {
                        AddCircle(b.Transform.Position, ring, GlobeCircleStyle.Reach, b.Owner.Index);
                    }
                }
                else if (r > 0 && !b.Owner.IsNeutral && (ShowHiddenBuildings || Seen(seen, metrics, b.Transform.Position)))
                {
                    AddCircle(b.Transform.Position, EnemyTowerUnits / (float)MapMetrics.UnitsPerCell, GlobeCircleStyle.Disc, b.Owner.Index);
                }
            }
        }

        // The ring of a tower's first occupant: preacher 0x500 units, firewarrior its shot reach, others none.
        private float OccupantRingCells(IWorldView view, int slot)
        {
            ReadOnlySpan<EntityId> occupants = view.Rosters.Of(slot, RosterKind.Occupants);
            if (occupants.Length == 0 || !view.Entities.Units.TryRead(occupants[0], out int unit))
            {
                return 0f;
            }

            ref readonly UnitData u = ref view.Entities.Units.Read(unit);
            int type = u.Definition.Value;
            UnitRole role = (uint)type < (uint)_roles.Length ? _roles[type] : UnitRole.Brave;
            if (role == UnitRole.Preacher)
            {
                return OccupantRangeUnits / (float)MapMetrics.UnitsPerCell;
            }

            if (role != UnitRole.Firewarrior)
            {
                return 0f;
            }

            CombatRules rules = view.Definitions.Source.Behaviour.Combat;
            UnitCombat combat = view.Definitions.Unit(u.Definition).Combat;
            int band = Math.Max(0, u.Transform.Altitude) / Math.Max(1, rules.RangeBandHeight);
            int reach = ((rules.RangeBand(band) * combat.GuardRadius) >> 8) + combat.TowerRadiusBonus;
            return ((reach | 1) << 8) / (float)MapMetrics.UnitsPerCell;
        }
    }
}
