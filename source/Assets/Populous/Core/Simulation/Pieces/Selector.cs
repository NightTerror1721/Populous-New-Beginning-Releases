using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Spatial;
using Populous.Simulation.Statuses;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Pieces
{
    /// <summary>
    /// Runs selectors over the spatial indices (plan F10.1 step 3): the cells around the centre (wrapping at the map edge), kinds,
    /// relation, role and definition lists, states and statuses, then sorts by distance and entity id (stable), applies the
    /// friendly cap and the pick rule. Allocates nothing once its buffer is warm.
    /// </summary>
    public sealed class Selector
    {
        private const int AirborneMargin = 48;

        private readonly EntityRegistry _entities;
        private readonly TerrainSampler _ground;
        private readonly ArgPool _pool;
        private readonly MapMetrics _metrics;
        private readonly ICarryQuery _carried;
        private readonly Buildings.FootprintMap _footprints;
        private readonly Buildings.IBuildingRostersView _rosters;
        private readonly Tribes.ITribeRelationsView _relations;
        private long _scanKey;

        /// <summary>
        /// A selector over a match's entities. <paramref name="carried"/> (optional) tells the units something carries: they
        /// count as airborne however low they are. <paramref name="footprints"/> (optional) finds the buildings standing on a
        /// cell for selectors with <see cref="SelectorSpec.Footprint"/>; with <paramref name="rosters"/> (optional) too,
        /// selectors with <see cref="SelectorSpec.Occupants"/> find the occupants standing on the map.
        /// <paramref name="relations"/> (optional) tells the allied tribes from the enemies (without it every other tribe is an
        /// enemy).
        /// </summary>
        public Selector(EntityRegistry entities, TerrainSampler ground, ArgPool pool, ICarryQuery carried = null,
            Buildings.FootprintMap footprints = null, Buildings.IBuildingRostersView rosters = null,
            Tribes.ITribeRelationsView relations = null)
        {
            _carried = carried;
            _footprints = footprints;
            _rosters = rosters;
            _relations = relations;
            _entities = entities ?? throw new ArgumentNullException(nameof(entities));
            _ground = ground;
            _pool = pool ?? throw new ArgumentNullException(nameof(pool));
            _metrics = entities.Metrics;
        }

        /// <summary>
        /// Fills <paramref name="into"/> with what <paramref name="spec"/> selects around <paramref name="frame"/>; returns the
        /// count. <paramref name="rng"/> is the random state of the random pick (advanced).
        /// </summary>
        public int Select(in SelectorSpec spec, in SelectorFrame frame, SelectionBuffer into, ref uint rng)
        {
            into.Clear();
            int size = frame.SizeOverride >= 0 ? frame.SizeOverride : spec.Size;
            CellCoord centre = _metrics.CellOf(frame.Centre);
            int radius;
            int minX;
            int minZ;
            int maxX;
            int maxZ;
            switch (spec.Shape)
            {
                case SelectorShape.Cell:
                    radius = 0;
                    break;
                case SelectorShape.Disc:
                    radius = (size + MapMetrics.UnitsPerCell - 1) >> MapMetrics.UnitsPerCellShift;
                    break;
                case SelectorShape.Spiral:
                    radius = MapSpiral.RingsFor(size);
                    break;
                default:
                    radius = size;
                    break;
            }

            if (spec.Shape == SelectorShape.Line)
            {
                WorldOffset delta = _metrics.Offset(frame.Centre, frame.Origin);
                int dx = delta.RawX >> MapMetrics.SubUnitsPerCellShift;
                int dz = delta.RawZ >> MapMetrics.SubUnitsPerCellShift;
                minX = centre.X + Math.Min(0, dx) - size;
                maxX = centre.X + Math.Max(0, dx) + size;
                minZ = centre.Z + Math.Min(0, dz) - size;
                maxZ = centre.Z + Math.Max(0, dz) + size;
            }
            else if (spec.Shape == SelectorShape.Block)
            {
                minX = centre.X - size;
                maxX = centre.X + size - 1;
                minZ = centre.Z - size;
                maxZ = centre.Z + size - 1;
            }
            else
            {
                minX = centre.X - radius;
                maxX = centre.X + radius;
                minZ = centre.Z - radius;
                maxZ = centre.Z + radius;
            }

            int side = _metrics.CellsPerSide;
            if (maxX - minX + 1 > side)
            {
                maxX = minX + side - 1;
            }

            if (maxZ - minZ + 1 > side)
            {
                maxZ = minZ + side - 1;
            }

            for (int z = minZ; z <= maxZ; z++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    if (!CellInShape(spec.Shape, size, centre, x, z, frame))
                    {
                        continue;
                    }

                    int cell = _metrics.CellIndex(new CellCoord(x, z));
                    _scanKey = ((long)(z - minZ) * (maxX - minX + 1)) + (x - minX); // a block keeps the scan order
                    if ((spec.Kinds & EntityKindMask.Units) != 0)
                    {
                        VisitUnits(in spec, in frame, cell, size, into);
                        if (spec.Occupants)
                        {
                            VisitOccupants(in spec, in frame, x, z, size, into);
                        }
                    }

                    if ((spec.Kinds & EntityKindMask.Buildings) != 0 && spec.Footprint)
                    {
                        VisitFootprint(in spec, in frame, x, z, into);
                        if (spec.PerCell)
                        {
                            Visit<BuildingData, BuildingFields>(_entities.Buildings, _entities.BuildingIndex, in spec, in frame, cell, size, into);
                        }
                    }
                    else if ((spec.Kinds & EntityKindMask.Buildings) != 0)
                    {
                        Visit<BuildingData, BuildingFields>(_entities.Buildings, _entities.BuildingIndex, in spec, in frame, cell, size, into);
                    }

                    if ((spec.Kinds & EntityKindMask.Scenery) != 0)
                    {
                        Visit<SceneryData, SceneryFields>(_entities.Scenery, _entities.SceneryIndex, in spec, in frame, cell, size, into);
                    }

                    if ((spec.Kinds & EntityKindMask.Vehicles) != 0)
                    {
                        Visit<VehicleData, VehicleFields>(_entities.Vehicles, _entities.VehicleIndex, in spec, in frame, cell, size, into);
                    }
                }
            }

            into.Sort();
            if (spec.FriendlyCap >= 0)
            {
                int own = 0;
                for (int i = 0; i < into.Count;)
                {
                    if (OwnerOf(into[i]) == frame.Tribe && ++own > spec.FriendlyCap)
                    {
                        into.RemoveAt(i);
                        continue;
                    }

                    i++;
                }
            }

            int count = spec.Count > 0 ? spec.Count : into.Count;
            switch (spec.Pick)
            {
                case SelectorPick.Nearest:
                    into.Truncate(count);
                    break;
                case SelectorPick.Farthest:
                    into.Reverse();
                    into.Truncate(count);
                    break;
                case SelectorPick.AtRandom:
                    int keep = Math.Min(count, into.Count);
                    for (int i = 0; i < keep; i++)
                    {
                        rng = Effects.EffectRandom.Next(rng);
                        int j = i + (int)((ulong)rng * (uint)(into.Count - i) >> 32);
                        into.Swap(i, j);
                    }

                    into.Truncate(keep);
                    break;
            }

            return into.Count;
        }

        private bool CellInShape(SelectorShape shape, int size, CellCoord centre, int x, int z, in SelectorFrame frame)
        {
            switch (shape)
            {
                case SelectorShape.Ring:
                    return Math.Max(Math.Abs(x - centre.X), Math.Abs(z - centre.Z)) == size;
                case SelectorShape.Round:
                {
                    int dx = x - centre.X;
                    int dz = z - centre.Z;
                    return (dx * dx) + (dz * dz) < (size + 1) * (size + 1);
                }

                case SelectorShape.Line:
                {
                    WorldOffset delta = _metrics.Offset(frame.Centre, frame.Origin);
                    long bx = delta.RawX >> MapMetrics.SubUnitsPerCellShift;
                    long bz = delta.RawZ >> MapMetrics.SubUnitsPerCellShift;
                    long px = x - centre.X;
                    long pz = z - centre.Z;
                    long lengthSquared = (bx * bx) + (bz * bz);
                    long t = lengthSquared == 0 ? 0 : Math.Max(0, Math.Min(lengthSquared, (px * bx) + (pz * bz)));
                    long qx = (px * lengthSquared) - (t * bx);
                    long qz = (pz * lengthSquared) - (t * bz);
                    long limit = size * Math.Max(1, lengthSquared);
                    return lengthSquared == 0 ? Math.Max(Math.Abs(px), Math.Abs(pz)) <= size : (qx * qx) + (qz * qz) <= limit * limit;
                }

                case SelectorShape.Spiral:
                    return MapSpiral.Order(x - centre.X, z - centre.Z) < size;
                default:
                    return true;
            }
        }

        private void VisitUnits(in SelectorSpec spec, in SelectorFrame frame, int cell, int size, SelectionBuffer into)
        {
            EntityPool<UnitData> pool = _entities.Units;
            for (int slot = _entities.UnitIndex.First(cell); slot != SpatialIndex.None; slot = _entities.UnitIndex.Next(slot))
            {
                ref UnitData unit = ref pool.AtSlot(slot);
                EntityId id = pool.IdAt(slot);
                if (id == frame.Exclude || pool.IsDestroyRequested(id))
                {
                    continue;
                }

                if (!UnitFits(in spec, frame.Tribe, in unit, id))
                {
                    continue;
                }

                if (!Within(spec.Shape, size, frame.Centre, unit.Transform.Position, out long key))
                {
                    continue;
                }

                into.Add(id, key);
            }
        }

        /// <summary>
        /// Whether the unit <paramref name="id"/> passes <paramref name="spec"/>'s filters for <paramref name="tribe"/>
        /// (relation, roles, lists, states, statuses; not the place). For units a piece finds another way, such as the people a
        /// whirlwind puts out of a building.
        /// </summary>
        public bool Fits(in SelectorSpec spec, TribeId tribe, EntityId id)
        {
            EntityPool<UnitData> pool = _entities.Units;
            if (id.Kind != EntityKind.Unit || !pool.IsAlive(id) || pool.IsDestroyRequested(id))
            {
                return false;
            }

            return UnitFits(in spec, tribe, in pool.Get(id), id);
        }

        private bool UnitFits(in SelectorSpec spec, TribeId tribe, in UnitData unit, EntityId id)
        {
            UnitRole role = _entities.Definitions.Unit(unit.Definition).Role;
            if (!RelationFits(spec.Relation, unit.Owner, tribe, role == UnitRole.Wild))
            {
                return false;
            }

            uint roleBit = 1u << (int)role;
            if ((spec.Roles != 0 && (spec.Roles & roleBit) == 0) || (spec.NotRoles & roleBit) != 0
                || (unit.Owner == tribe && (spec.NotOwnRoles & roleBit) != 0)
                || !ListFits(spec.IncludeList, spec.ExcludeList, unit.Definition.Value))
            {
                return false;
            }

            UnitStateMask states = StatesOf(in unit, id, role);
            // Dying units are out of selectors unless a selector asks for them (plan F10.5), or for a thrown death's body.
            UnitStateMask forbid = (spec.Require & UnitStateMask.Dying) != 0 || (spec.ThrownDying && IsThrownDying(in unit))
                ? spec.Forbid
                : spec.Forbid | UnitStateMask.Dying;
            if ((states & spec.Require) != spec.Require || (states & forbid) != 0)
            {
                return false;
            }

            if (!spec.SeeHidden && (states & UnitStateMask.Hidden) != 0 && unit.Owner != tribe)
            {
                return false;
            }

            if ((spec.RequireStatus >= 0 && unit.Statuses.IndexOf(DefinitionIndex.FromInt(spec.RequireStatus)) < 0)
                || (spec.ForbidStatus >= 0 && unit.Statuses.IndexOf(DefinitionIndex.FromInt(spec.ForbidStatus)) >= 0))
            {
                return false;
            }

            return true;
        }

        private void Visit<T, TAccess>(EntityPool<T> pool, SpatialIndex index, in SelectorSpec spec, in SelectorFrame frame, int cell, int size,
            SelectionBuffer into)
            where T : struct
            where TAccess : struct, IEntityAccess<T>
        {
            TAccess access = default;
            for (int slot = index.First(cell); slot != SpatialIndex.None; slot = index.Next(slot))
            {
                ref T data = ref pool.AtSlot(slot);
                EntityId id = pool.IdAt(slot);
                if (id == frame.Exclude || pool.IsDestroyRequested(id) || !RelationFits(spec.Relation, access.OwnerOf(in data), frame.Tribe, false))
                {
                    continue;
                }

                if (!Within(spec.Shape, size, frame.Centre, access.TransformOf(ref data).Position, out long key))
                {
                    continue;
                }

                into.Add(id, key);
            }
        }

        // The occupants the original keeps on the map (SelectorSpec.Occupants) of the building whose footprint holds the cell,
        // each at its own cell only (so once however many of the building's cells are scanned).
        private void VisitOccupants(in SelectorSpec spec, in SelectorFrame frame, int x, int z, int size, SelectionBuffer into)
        {
            CellCoord cell = _metrics.WrapCell(x, z);
            if (_footprints == null || _rosters == null || !_footprints.TryGetBuilding(cell, out int slot) || !_entities.Buildings.IsAliveSlot(slot)
                || !Buildings.HutOccupancy.StaysOnTheMap(_entities.Definitions, _entities.Buildings.AtSlot(slot).Definition))
            {
                return;
            }

            EntityId building = _entities.Buildings.IdAt(slot);
            EntityPool<UnitData> pool = _entities.Units;
            ReadOnlySpan<EntityId> occupants = _rosters.Of(slot, Buildings.RosterKind.Occupants);
            for (int i = 0; i < occupants.Length; i++)
            {
                EntityId id = occupants[i];
                if (id == frame.Exclude || !pool.IsAlive(id) || pool.IsDestroyRequested(id))
                {
                    continue;
                }

                ref UnitData unit = ref pool.Get(id);
                if (unit.Inside != building || _metrics.CellOf(unit.Transform.Position) != cell
                    || !UnitFits(in spec, frame.Tribe, in unit, id)
                    || !Within(spec.Shape, size, frame.Centre, unit.Transform.Position, out long key))
                {
                    continue;
                }

                into.Add(id, key);
            }
        }

        // The building whose footprint holds the cell (each building once, unless perCell, at its distance from the centre).
        private void VisitFootprint(in SelectorSpec spec, in SelectorFrame frame, int x, int z, SelectionBuffer into)
        {
            if (_footprints == null || !_footprints.TryGetBuilding(_metrics.WrapCell(x, z), out int slot) || !_entities.Buildings.IsAliveSlot(slot))
            {
                return;
            }

            EntityId id = _entities.Buildings.IdAt(slot);
            ref BuildingData data = ref _entities.Buildings.AtSlot(slot);
            if (id == frame.Exclude || _entities.Buildings.IsDestroyRequested(id) || !RelationFits(spec.Relation, data.Owner, frame.Tribe, false))
            {
                return;
            }

            for (int i = 0; !spec.PerCell && i < into.Count; i++)
            {
                if (into[i] == id)
                {
                    return;
                }
            }

            Within(spec.Shape, 0, frame.Centre, data.Transform.Position, out long key);
            into.Add(id, key);
        }

        private bool IsThrownDying(in UnitData unit) => _entities.Definitions.Content.IsThrownDying(in unit);

        private UnitStateMask StatesOf(in UnitData unit, EntityId id, UnitRole role)
        {
            UnitStateMask states = UnitStateMask.None;
            if (!unit.Inside.IsNone)
            {
                states |= unit.Inside.Kind == EntityKind.Building ? UnitStateMask.Inside | UnitStateMask.InBuilding : UnitStateMask.Inside;
            }

            if (unit.Life == Populous.Simulation.Units.UnitLife.Dying)
            {
                states |= UnitStateMask.Dying;
            }

            // A flying hunter's victim is carried too: no hazard takes it from the hand.
            if ((_carried != null && _carried.IsCarried(id)) || Behaviours.ActivityMachine.IsLocked(in unit))
            {
                states |= UnitStateMask.Airborne | UnitStateMask.Carried;
            }
            else if (unit.Transform.Altitude > _ground.HeightAt(unit.Transform.Position) + AirborneMargin)
            {
                states |= UnitStateMask.Airborne;
            }

            if (unit.Statuses.Has(StatusModifierKind.Ghost))
            {
                states |= UnitStateMask.Ghost;
            }

            if (unit.Statuses.Has(StatusModifierKind.HiddenFromOthers))
            {
                states |= UnitStateMask.Hidden;
            }

            if (role == UnitRole.Shaman)
            {
                states |= UnitStateMask.Shaman;
            }

            if (unit.Statuses.Has(StatusModifierKind.OwnerOverride))
            {
                states |= UnitStateMask.Hypnotised;
            }

            if (unit.Activity.Kind == Behaviours.ActivityKinds.Flee)
            {
                states |= UnitStateMask.Fleeing;
            }
            else if (unit.Activity.Kind == Behaviours.ActivityKinds.Listen)
            {
                states |= UnitStateMask.Listening;
            }

            return states;
        }

        private bool RelationFits(RelationMask relation, TribeId owner, TribeId tribe, bool wild)
        {
            if (wild)
            {
                return (relation & RelationMask.Wild) != 0;
            }

            if (owner.IsNeutral)
            {
                return (relation & RelationMask.Neutral) != 0;
            }

            if (owner == tribe)
            {
                return (relation & RelationMask.Own) != 0;
            }

            bool ally = _relations != null && _relations.IsAllied(tribe, owner);
            return (relation & (ally ? RelationMask.Ally : RelationMask.Enemy)) != 0;
        }

        private bool ListFits(int include, int exclude, int definition)
        {
            if (include >= 0 && !InList(include, definition))
            {
                return false;
            }

            return exclude < 0 || !InList(exclude, definition);
        }

        private bool InList(int offset, int value)
        {
            int count = _pool[offset];
            for (int i = 1; i <= count; i++)
            {
                if (_pool[offset + i] == value)
                {
                    return true;
                }
            }

            return false;
        }

        private bool Within(SelectorShape shape, int size, WorldCoord centre, WorldCoord position, out long key)
        {
            key = shape == SelectorShape.Block ? _scanKey : _metrics.DistanceSquaredRaw(centre, position);
            if (shape != SelectorShape.Disc)
            {
                return true;
            }

            return _metrics.IsWithinUnits(centre, position, size);
        }

        private TribeId OwnerOf(EntityId id)
        {
            switch (id.Kind)
            {
                case EntityKind.Unit:
                    return _entities.Units.Get(id).Owner;
                case EntityKind.Building:
                    return _entities.Buildings.Get(id).Owner;
                case EntityKind.Scenery:
                    return _entities.Scenery.Get(id).Owner;
                case EntityKind.Vehicle:
                    return _entities.Vehicles.Get(id).Owner;
                default:
                    return TribeId.Neutral;
            }
        }
    }
}
