using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Data.Levels;
using Populous.Data.Ui;
using Populous.Simulation;
using Populous.Simulation.Buildings;
using Populous.Simulation.Combat;
using Populous.Simulation.Entities;
using Populous.Simulation.Terrain;
using Populous.Simulation.Triggers;
using Populous.Simulation.Visibility;
using Unity.Collections;

namespace Populous.UI.Scanner
{
    /// <summary>
    /// What the scanner shows of the world, gathered once per world update: buildings (tribe colour 2), discoveries (dark),
    /// wild people (grey), tribe people (colour 1) and shamans (on top). Tribe people inside a building or a vehicle, and the
    /// dead (corpse and soul), are not shown. Another tribe's people and buildings show only on cells the local tribe watches
    /// (Q8, the original rule): the round of cells within the sight of each of its drum towers with someone inside
    /// (<see cref="TowerSight"/>: the last occupant's tower sight + that × the ground height / 2048), unless the settings show
    /// them all. Fights (the original's internal model 8) are listed for the overlay.
    /// </summary>
    public sealed class ScannerDotSource : IDisposable
    {
        private readonly ScannerSettings _settings;
        private readonly List<int> _discoveries = new List<int>();
        private readonly List<ScannerDot> _shamans = new List<ScannerDot>(8);
        private NativeArray<ScannerDot> _dots;
        private WorldCoord[] _fights = new WorldCoord[16];
        private int[] _watch = Array.Empty<int>();
        private int _watchStamp;
        private bool[] _shamanTypes = Array.Empty<bool>();
        private IWorldView _view;
        private TribeId _local;

        /// <summary>A source for <paramref name="settings"/>.</summary>
        public ScannerDotSource(ScannerSettings settings)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _dots = new NativeArray<ScannerDot>(1024, Allocator.Persistent);
        }

        /// <summary>The dots of the last <see cref="Collect"/>; the first <see cref="Count"/> are valid.</summary>
        public NativeArray<ScannerDot> Dots => _dots;

        /// <summary>Dots gathered.</summary>
        public int Count { get; private set; }

        /// <summary>Active fights' centres of the last <see cref="Collect"/>; the first <see cref="FightCount"/> are valid.</summary>
        public ReadOnlySpan<WorldCoord> Fights => new ReadOnlySpan<WorldCoord>(_fights, 0, FightCount);

        /// <summary>Fights gathered.</summary>
        public int FightCount { get; private set; }

        /// <summary>Watches <paramref name="view"/> for the player of <paramref name="local"/>.</summary>
        public void Bind(IWorldView view, TribeId local)
        {
            _view = view;
            _local = local;
            _discoveries.Clear();
            Count = 0;
            FightCount = 0;
            if (view == null)
            {
                return;
            }

            if (_watch.Length != view.Map.Metrics.CellCount)
            {
                _watch = new int[view.Map.Metrics.CellCount];
                _watchStamp = 0;
            }

            _shamanTypes = new bool[view.Definitions.UnitCount];
            for (int i = 0; i < _shamanTypes.Length; i++)
            {
                _shamanTypes[i] = view.Definitions.Unit(DefinitionIndex.FromInt(i)).Role == UnitRole.Shaman;
            }

            ITriggerTableView triggers = view.Triggers;
            for (int i = 0; i < triggers.Count; i++)
            {
                if (IsDiscovery(triggers[i].Source))
                {
                    _discoveries.Add(i);
                }
            }
        }

        /// <summary>True when <paramref name="trigger"/> gives a spell or a building (the importer turns every discovery into one).</summary>
        public static bool IsDiscovery(LevelTrigger trigger)
        {
            if (trigger == null)
            {
                return false;
            }

            var one = new[] { trigger };
            Span<bool> hit = stackalloc bool[1];
            RewardDiscoveries.Mark(one, "spell-permanent", "spell-charges", "spell", _ => 0, hit);
            RewardDiscoveries.Mark(one, "building-permanent", "building-uses", "building", _ => 0, hit);
            return hit[0];
        }

        /// <summary>True when the local tribe watches <paramref name="cell"/> (after <see cref="Collect"/>).</summary>
        public bool IsWatched(CellCoord cell) =>
            _view != null && _watchStamp != 0 && _watch[_view.Map.Metrics.CellIndex(cell)] == _watchStamp;

        /// <summary>
        /// Every tribe's people and buildings, seen or not, whatever the settings say (plan F19.7 Q5 a: a spectator sees all).
        /// </summary>
        public bool ShowAll { get; set; }

        /// <summary>Gathers the dots for a texture of <paramref name="side"/> pixels. 0 B once the arrays are big enough.</summary>
        public void Collect(int side)
        {
            Count = 0;
            FightCount = 0;
            if (_view == null)
            {
                return;
            }

            IWorldView view = _view;
            MapMetrics metrics = view.Map.Metrics;
            UpdateWatch(view, metrics);
            int worldRaw = metrics.WorldRawSize;
            bool showPeople = ShowAll || _settings.ShowHiddenPeople, showBuildings = ShowAll || _settings.ShowHiddenBuildings;

            EntityPoolView<BuildingData> buildings = view.Entities.Buildings;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (!buildings.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly BuildingData b = ref buildings.Read(slot);
                if (b.Owner.IsNeutral || (b.Owner != _local && ((!showBuildings && !Watched(metrics, b.Transform.Position))
                    || Fogged(view, metrics, b.Transform.Position, false))))
                {
                    continue;
                }

                Add(b.Transform.Position, ScannerDotKind.Building, b.Owner.Index, worldRaw, side);
            }

            // F13.12 PR C: the buildings remembered out of sight, standing or not.
            MemoryRecords<BuildingData> known = ShowAll ? null : view.Visibility.RememberedBuildings(_local);
            for (int slot = 0; known != null && slot < known.HighWater; slot++)
            {
                if (known.IdAt(slot).IsNone)
                {
                    continue;
                }

                ref readonly BuildingData b = ref known.At(slot);
                if (!b.Owner.IsNeutral && b.Owner != _local && (showBuildings || Watched(metrics, b.Transform.Position)))
                {
                    Add(b.Transform.Position, ScannerDotKind.Building, b.Owner.Index, worldRaw, side);
                }
            }

            ITriggerTableView triggers = view.Triggers;
            for (int i = 0; i < _discoveries.Count; i++)
            {
                int index = _discoveries[i];
                if (index < triggers.Count && !triggers.State(index).Spent && !Fogged(view, metrics, triggers[index].Position, true))
                {
                    Add(triggers[index].Position, ScannerDotKind.Discovery, ScannerColours.NoTribe, worldRaw, side);
                }
            }

            _shamans.Clear();
            EntityPoolView<UnitData> units = view.Entities.Units;
            bool[] shamanTypes = _shamanTypes;
            for (int slot = 0; slot < units.HighWater; slot++)
            {
                if (!units.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly UnitData u = ref units.Read(slot);
                if (u.Life != Populous.Simulation.Units.UnitLife.Alive)
                {
                    continue; // the dead (corpse and soul) are no one any more
                }

                if (u.Owner.IsNeutral)
                {
                    if (Fogged(view, metrics, u.Transform.Position, false))
                    {
                        continue;
                    }

                    Add(u.Transform.Position, ScannerDotKind.Wild, ScannerColours.NoTribe, worldRaw, side);
                    continue;
                }

                if (u.Inside.Kind != EntityKind.None || (u.Owner != _local && ((!showPeople && !Watched(metrics, u.Transform.Position))
                    || Fogged(view, metrics, u.Transform.Position, false))))
                {
                    continue;
                }

                int type = u.Definition.Value;
                if ((uint)type < (uint)shamanTypes.Length && shamanTypes[type])
                {
                    _shamans.Add(DotOf(u.Transform.Position, ScannerDotKind.Shaman, u.Owner.Index, worldRaw, side));
                    continue;
                }

                Add(u.Transform.Position, ScannerDotKind.Person, u.Owner.Index, worldRaw, side);
            }

            for (int i = 0; i < _shamans.Count; i++)
            {
                Put(_shamans[i]);
            }

            IFightStoreView fights = view.Fights;
            for (int f = 0; f < fights.Capacity; f++)
            {
                ref readonly Fight fight = ref fights.Get(f);
                if (!fight.Active || Fogged(view, metrics, fight.Centre, false))
                {
                    continue;
                }

                if (FightCount == _fights.Length)
                {
                    Array.Resize(ref _fights, _fights.Length * 2);
                }

                _fights[FightCount++] = fight.Centre;
            }
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            if (_dots.IsCreated)
            {
                _dots.Dispose();
            }
        }

        private static ScannerDot DotOf(WorldCoord p, ScannerDotKind kind, int tribe, int worldRaw, int side) => new ScannerDot
        {
            X = (short)ScannerImage.PixelOf(p.RawX, worldRaw, side),
            Y = (short)ScannerImage.PixelOf(p.RawZ, worldRaw, side),
            Kind = (byte)kind,
            Tribe = (byte)(tribe >= 0 && tribe < ScannerColours.NoTribe ? tribe : ScannerColours.NoTribe),
        };

        private void Add(WorldCoord p, ScannerDotKind kind, int tribe, int worldRaw, int side) => Put(DotOf(p, kind, tribe, worldRaw, side));

        private void Put(in ScannerDot dot)
        {
            if (Count == _dots.Length)
            {
                var bigger = new NativeArray<ScannerDot>(_dots.Length * 2, Allocator.Persistent);
                NativeArray<ScannerDot>.Copy(_dots, bigger, Count);
                _dots.Dispose();
                _dots = bigger;
            }

            _dots[Count++] = dot;
        }

        // F13.12: another tribe's thing the local tribe is not shown (a lasting place once explored stays; a spectator sees all).
        private bool Fogged(IWorldView view, in MapMetrics metrics, WorldCoord p, bool lasting)
        {
            Populous.Simulation.Visibility.IVisibilityView fog = view.Visibility;
            if (ShowAll || fog == null || !fog.Enabled)
            {
                return false;
            }

            CellCoord cell = metrics.CellOf(p);
            return lasting ? !fog.IsExplored(_local, cell) : !fog.IsShown(_local, cell);
        }

        private bool Watched(in MapMetrics metrics, WorldCoord p) => _watch[metrics.CellIndex(metrics.CellOf(p))] == _watchStamp;

        // The cells the local tribe's manned drum towers see (in the original: the round of cells within the sight radius).
        private void UpdateWatch(IWorldView view, in MapMetrics metrics)
        {
            _watchStamp++;
            if (_watchStamp == int.MaxValue)
            {
                Array.Clear(_watch, 0, _watch.Length);
                _watchStamp = 1;
            }

            EntityPoolView<BuildingData> buildings = view.Entities.Buildings;
            TerrainSampler sampler = default;
            bool sampled = false;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (!buildings.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly BuildingData b = ref buildings.Read(slot);
                if (b.Owner != _local || b.Phase != BuildingPhase.Active || !view.Definitions.Building(b.Definition).Has(BuildingRoles.Garrison))
                {
                    continue;
                }

                ReadOnlySpan<EntityId> occupants = view.Rosters.Of(slot, RosterKind.Occupants);
                if (occupants.Length == 0 || !view.Entities.Units.TryRead(occupants[occupants.Length - 1], out int occupant))
                {
                    continue;
                }

                if (!sampled)
                {
                    sampler = new TerrainSampler(view.Map);
                    sampled = true;
                }

                int sight = view.Definitions.Unit(view.Entities.Units.Read(occupant).Definition).Combat.TowerSightCells;
                int height = Math.Max(0, sampler.HeightAt(b.Transform.Position));
                int r = sight + (int)((long)sight * height / TowerSight.HeightPerSight);
                if (r <= 0)
                {
                    continue;
                }

                CellCoord at = metrics.CellOf(b.Transform.Position);
                int limit = (r + 1) * (r + 1);
                for (int dz = -r; dz <= r; dz++)
                {
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if ((dx * dx) + (dz * dz) < limit)
                        {
                            _watch[metrics.CellIndex(metrics.WrapCell(at.X + dx, at.Z + dz))] = _watchStamp;
                        }
                    }
                }
            }
        }
    }
}
