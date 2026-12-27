using System;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Spatial;
using Populous.Simulation.Terrain;
using Populous.Simulation.Units;
using Populous.Simulation.Vehicles;

namespace Populous.Simulation.Selection
{
    /// <summary>
    /// Owns the selection fields of the units (plan F6, D1 and D2): <see cref="UnitData.Selected"/> and
    /// <see cref="UnitData.Groups"/> are written here and nowhere else, only by the selection commands. Every operation acts
    /// for one tribe and touches only its live units; a change bumps the tribe's version and raises one
    /// <see cref="SimEventKinds.SelectionChanged"/> per tribe and tick at most. Allocation-free, except a scratch array that
    /// follows the units pool when it grows.
    /// </summary>
    /// <remarks>
    /// The operations that replace the selection with a set (box, list, group) first mark the new set, then walk the tribe's
    /// units once to make the flags equal the marks: the version changes only when a flag really changes, and an empty set
    /// leaves the selection as it was (the original's empty-box rule).
    /// </remarks>
    public sealed class SelectionModel : ISelectionView, IStateHashable, IUnitReleaseListener
    {
        private const int TribeSlots = TribeId.MaxTribes + 1;

        private readonly EntityRegistry _entities;
        private readonly int[] _versions = new int[TribeSlots];
        private readonly int[] _countValue = new int[TribeSlots];
        private readonly int[] _countVersion = new int[TribeSlots];
        private readonly long[] _countTick = new long[TribeSlots];
        private readonly long[] _eventTick = new long[TribeSlots];
        private bool[] _marks = Array.Empty<bool>();
        private ISimEventWriter _events;
        private IWorldView _clock;
        private VehicleCrew _crew;

        internal SelectionModel(EntityRegistry entities, SelectionRules rules)
        {
            _entities = entities ?? throw new ArgumentNullException(nameof(entities));
            if (!rules.IsValid)
            {
                throw new ArgumentException("the selection rules are not valid", nameof(rules));
            }

            Rules = rules;
            for (int i = 0; i < TribeSlots; i++)
            {
                _countTick[i] = -1;
                _eventTick[i] = -1;
            }
        }

        /// <inheritdoc />
        public SelectionRules Rules { get; }

        /// <summary>
        /// From now on, changes raise <see cref="SimEventKinds.SelectionChanged"/> stamped with <paramref name="clock"/>'s
        /// tick. Called by the world after the level's units exist.
        /// </summary>
        internal void AttachEvents(ISimEventWriter events, IWorldView clock)
        {
            _events = events ?? throw new ArgumentNullException(nameof(events));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        }

        /// <summary>
        /// From now on, selecting or deselecting a rider does the same to the other riders of its vehicle. Called by the world.
        /// </summary>
        internal void AttachCrew(VehicleCrew crew) => _crew = crew;

        /// <inheritdoc />
        public int VersionOf(TribeId tribe) => _versions[tribe.Raw];

        /// <inheritdoc />
        public int CountOf(TribeId tribe)
        {
            int raw = tribe.Raw;
            long tick = _clock?.Tick ?? -1;
            if (tick >= 0 && _countTick[raw] == tick && _countVersion[raw] == _versions[raw])
            {
                return _countValue[raw];
            }

            int count = 0;
            if (!tribe.IsNeutral)
            {
                EntityPool<UnitData> units = _entities.Units;
                foreach (int slot in units.Slots)
                {
                    ref readonly UnitData unit = ref units.ReadAtSlot(slot);
                    if (unit.Selected && unit.Owner == tribe)
                    {
                        count++;
                    }
                }
            }

            _countValue[raw] = count;
            _countVersion[raw] = _versions[raw];
            _countTick[raw] = tick;
            return count;
        }

        /// <inheritdoc />
        public bool IsSelected(EntityId unit) =>
            unit.Kind == EntityKind.Unit && _entities.Units.IsAlive(unit) && _entities.Units.ReadAtSlot(unit.Index).Selected;

        /// <inheritdoc />
        public CommandGroupMask GroupsOf(EntityId unit) =>
            unit.Kind == EntityKind.Unit && _entities.Units.IsAlive(unit) ? _entities.Units.ReadAtSlot(unit.Index).Groups : CommandGroupMask.None;

        /// <inheritdoc />
        public int CountInGroup(TribeId tribe, int group)
        {
            if (tribe.IsNeutral || !Rules.IsGroup(group))
            {
                return 0;
            }

            int count = 0;
            EntityPool<UnitData> units = _entities.Units;
            foreach (int slot in units.Slots)
            {
                ref readonly UnitData unit = ref units.ReadAtSlot(slot);
                if (unit.Owner == tribe && unit.Groups.Contains(group))
                {
                    count++;
                }
            }

            return count;
        }

        /// <inheritdoc />
        public SelectedUnits Selected(TribeId tribe) => new SelectedUnits(_entities.Units, tribe);

        /// <summary>
        /// True when <paramref name="tribe"/> may select <paramref name="unit"/>: a playable tribe, a live unit it owns whose
        /// destruction was not requested, of a selectable definition. Units inside vehicles or buildings join here when they
        /// exist (plan F6, Q11).
        /// </summary>
        public bool IsSelectable(EntityId unit, TribeId tribe) =>
            !tribe.IsNeutral && unit.Kind == EntityKind.Unit && _entities.Units.IsAlive(unit) && IsSelectableSlot(unit.Index, tribe);

        /// <summary>
        /// True when <paramref name="tribe"/> may select <paramref name="shaman"/> from her panel portrait (which also refuses
        /// a ghost): as <see cref="IsSelectable"/>, but inside a building too (a drum tower, a hut); never imprisoned nor
        /// sealed in the vault.
        /// </summary>
        public bool IsShamanSelectable(EntityId shaman, TribeId tribe)
        {
            if (tribe.IsNeutral || shaman.Kind != EntityKind.Unit || !_entities.Units.IsAlive(shaman) || !IsSelectableSlot(shaman.Index, tribe, inside: true))
            {
                return false;
            }

            ref readonly UnitData unit = ref _entities.Units.ReadAtSlot(shaman.Index);
            return !unit.Statuses.Has(Statuses.StatusModifierKind.Ghost) && unit.Activity.Kind != Behaviours.ActivityKinds.Imprisoned;
        }

        /// <summary>
        /// True when the followers page may select <paramref name="unit"/> for <paramref name="tribe"/>: as
        /// <see cref="IsSelectable"/>, but inside a building too (huts, towers, training); never imprisoned.
        /// </summary>
        public bool IsListSelectable(EntityId unit, TribeId tribe) =>
            !tribe.IsNeutral && unit.Kind == EntityKind.Unit && _entities.Units.IsAlive(unit) && IsSelectableSlot(unit.Index, tribe, inside: true)
            && _entities.Units.ReadAtSlot(unit.Index).Activity.Kind != Behaviours.ActivityKinds.Imprisoned;

        /// <summary>
        /// Adds the tribe's shaman to its selection from her panel portrait (type 7): she is picked even inside a building
        /// (<see cref="IsShamanSelectable"/>); aboard a vehicle the other riders are deselected, as the original does there
        /// (not <see cref="Select"/>'s whole crew). False, and nothing changes, when she may not be picked.
        /// </summary>
        public bool SelectShaman(TribeId tribe, EntityId shaman)
        {
            if (!IsShamanSelectable(shaman, tribe))
            {
                return false;
            }

            EntityPool<UnitData> units = _entities.Units;
            ref UnitData data = ref units.AtSlot(shaman.Index);
            bool changed = !data.Selected;
            data.Selected = true;
            if (_crew != null && data.InVehicle)
            {
                for (int seat = 0; seat < _crew.MaxSeats; seat++)
                {
                    EntityId other = _crew.At(data.Inside.Index, seat);
                    if (!other.IsNone && other.Index != shaman.Index && units.ReadAtSlot(other.Index).Selected)
                    {
                        units.AtSlot(other.Index).Selected = false;
                        changed = true;
                    }
                }
            }

            if (changed)
            {
                Changed(tribe);
            }

            return true;
        }

        /// <summary>
        /// Selects (or, with <see cref="SelectionMode.Toggle"/>, flips) one unit for <paramref name="tribe"/>; Replace clears
        /// the tribe's other selected units first. False, and nothing changes, when the unit is not selectable for it.
        /// </summary>
        public bool Select(TribeId tribe, EntityId unit, SelectionMode mode)
        {
            if (!IsSelectable(unit, tribe) || mode > SelectionMode.Toggle)
            {
                return false;
            }

            ref UnitData data = ref _entities.Units.AtSlot(unit.Index);
            bool changed;
            switch (mode)
            {
                case SelectionMode.Replace:
                    changed = DeselectAll(tribe, unit.Index) > 0;
                    changed |= !data.Selected;
                    data.Selected = true;
                    break;
                case SelectionMode.Add:
                    changed = !data.Selected;
                    data.Selected = true;
                    break;
                default:
                    data.Selected = !data.Selected;
                    changed = true;
                    break;
            }

            changed |= SetCompanions(unit.Index, tribe, data.Selected);
            if (changed)
            {
                Changed(tribe);
            }

            return true;
        }

        /// <summary>
        /// Selects the tribe's selectable units inside <paramref name="box"/> (Replace or Add). Returns how many are inside;
        /// 0 leaves the selection unchanged, as the original's empty box. Toggle is not a box mode (0).
        /// </summary>
        public int SelectInBox(TribeId tribe, in GroundBox box, SelectionMode mode)
        {
            if (tribe.IsNeutral || mode > SelectionMode.Add)
            {
                return 0;
            }

            EnsureMarks();
            MapMetrics metrics = _entities.Metrics;
            EntityPool<UnitData> units = _entities.Units;
            SpatialIndex index = _entities.UnitIndex;
            CellRegion region = box.BoundingCells(metrics);
            int found = 0;
            for (int i = 0; i < region.Count; i++)
            {
                int cell = metrics.CellIndex(region.CellAt(i, metrics));
                for (int slot = index.First(cell); slot != SpatialIndex.None; slot = index.Next(slot))
                {
                    if (!_marks[slot] && IsSelectableSlot(slot, tribe) && box.Contains(units.ReadAtSlot(slot).Transform.Position, metrics))
                    {
                        _marks[slot] = true;
                        found += 1 + MarkCompanions(slot, tribe);
                    }
                }
            }

            return ApplyMarks(tribe, found, mode);
        }

        /// <summary>
        /// Selects the listed units (Replace or Add), skipping ids that are dead, foreign, of another kind or not
        /// selectable, and duplicates. With <paramref name="inside"/> people inside buildings are taken too
        /// (<see cref="IsListSelectable"/>). Returns how many were taken; 0 leaves the selection unchanged.
        /// </summary>
        public int SelectListed(TribeId tribe, ReadOnlySpan<EntityId> units, SelectionMode mode, bool inside = false)
        {
            if (tribe.IsNeutral || mode > SelectionMode.Add)
            {
                return 0;
            }

            EnsureMarks();
            int found = 0;
            for (int i = 0; i < units.Length; i++)
            {
                EntityId unit = units[i];
                if ((inside ? IsListSelectable(unit, tribe) : IsSelectable(unit, tribe)) && !_marks[unit.Index])
                {
                    _marks[unit.Index] = true;
                    found += 1 + MarkCompanions(unit.Index, tribe);
                }
            }

            return ApplyMarks(tribe, found, mode);
        }

        /// <summary>Deselects every unit of <paramref name="tribe"/>; returns how many were selected.</summary>
        public int Clear(TribeId tribe)
        {
            if (tribe.IsNeutral)
            {
                return 0;
            }

            int cleared = DeselectAll(tribe, -1);
            if (cleared > 0)
            {
                Changed(tribe);
            }

            return cleared;
        }

        /// <summary>
        /// Makes command group <paramref name="group"/> exactly the tribe's selection (Shift + key): selected units join it,
        /// the others leave it. Returns the group's size; −1 for a group outside the rules.
        /// </summary>
        public int AssignGroup(TribeId tribe, int group)
        {
            if (tribe.IsNeutral || !Rules.IsGroup(group))
            {
                return -1;
            }

            int members = 0;
            bool changed = false;
            EntityPool<UnitData> units = _entities.Units;
            foreach (int slot in units.Slots)
            {
                ref UnitData unit = ref units.AtSlot(slot);
                if (unit.Owner != tribe)
                {
                    continue;
                }

                CommandGroupMask wanted = unit.Selected ? unit.Groups.With(group) : unit.Groups.Without(group);
                if (wanted != unit.Groups)
                {
                    unit.Groups = wanted;
                    changed = true;
                }

                members += unit.Selected ? 1 : 0;
            }

            if (changed)
            {
                Changed(tribe);
            }

            return members;
        }

        /// <summary>
        /// Selects the selectable members of command group <paramref name="group"/> (key: Replace; Ctrl + key: Add). Returns
        /// how many; 0 (an empty group, or none selectable) leaves the selection unchanged, as the original clears only when
        /// a member can be selected.
        /// </summary>
        public int SelectGroup(TribeId tribe, int group, SelectionMode mode)
        {
            if (tribe.IsNeutral || !Rules.IsGroup(group) || mode > SelectionMode.Add)
            {
                return 0;
            }

            EnsureMarks();
            int found = 0;
            EntityPool<UnitData> units = _entities.Units;
            foreach (int slot in units.Slots)
            {
                if (units.ReadAtSlot(slot).Groups.Contains(group) && IsSelectableSlot(slot, tribe))
                {
                    _marks[slot] = true;
                    found++;
                }
            }

            return ApplyMarks(tribe, found, mode);
        }

        /// <summary>
        /// A trained person takes the place of the occupant it came from (plan F11.6): it gets its selection and command groups.
        /// </summary>
        internal void Inherit(in UnitData from, ref UnitData to)
        {
            if (!from.Selected && from.Groups.IsEmpty)
            {
                return;
            }

            to.Selected = from.Selected;
            to.Groups = from.Groups;
            if (!to.Owner.IsNeutral)
            {
                Changed(to.Owner);
            }
        }

        /// <summary>
        /// A unit changed owner (conversion, F11; called by the code that changes it): its flags are cleared, and its old
        /// tribe's selection changed if it had any.
        /// </summary>
        internal void OnOwnerChanged(ref UnitData unit, TribeId previousOwner)
        {
            if (!unit.Selected && unit.Groups.IsEmpty)
            {
                return;
            }

            unit.Selected = false;
            unit.Groups = CommandGroupMask.None;
            if (!previousOwner.IsNeutral)
            {
                Changed(previousOwner);
            }
        }

        /// <summary>
        /// A unit is about to be released (it died or was removed): if it was selected, its tribe's selection changed, so
        /// views that redraw on <c>selection.changed</c> drop it the same tick. Its group flags go with the slot.
        /// </summary>
        void IUnitReleaseListener.OnUnitReleasing(ref UnitData unit) => Deselect(ref unit);

        /// <summary>
        /// Selects the people inside <paramref name="building"/> from its info popup (plan F9.16; the original's popup slot
        /// click, action 42 / 97): one occupant <paramref name="unit"/> with <paramref name="mode"/>, or every occupant (unit
        /// none: Add selects them, Toggle deselects them). Occupants of the tribe only; false when nothing matched.
        /// </summary>
        public bool SelectInBuilding(TribeId tribe, EntityId building, EntityId unit, SelectionMode mode)
        {
            if (tribe.IsNeutral || mode > SelectionMode.Toggle)
            {
                return false;
            }

            EntityPool<UnitData> units = _entities.Units;
            if (!unit.IsNone)
            {
                if (unit.Kind != EntityKind.Unit || !units.IsAlive(unit))
                {
                    return false;
                }

                ref UnitData data = ref units.Get(unit);
                if (data.Owner != tribe || data.Inside != building)
                {
                    return false;
                }

                if (mode == SelectionMode.Replace)
                {
                    DeselectAll(tribe, unit.Index);
                }

                data.Selected = mode != SelectionMode.Toggle || !data.Selected;
                Changed(tribe);
                return true;
            }

            bool any = false;
            foreach (int slot in units.Slots)
            {
                ref UnitData data = ref units.AtSlot(slot);
                if (data.Owner == tribe && data.Inside == building)
                {
                    data.Selected = mode != SelectionMode.Toggle;
                    any = true;
                }
            }

            if (any)
            {
                Changed(tribe);
            }

            return any;
        }

        /// <summary>
        /// Selects, from a worship site's info popup (plan F12.5.7, as <see cref="SelectInBuilding"/> for a building's), one of
        /// <paramref name="members"/> (the people the popup lists) or, with no unit, all of them: Replace, Add or Toggle (all:
        /// Add selects, Toggle deselects). Like an occupant, a listed person is picked even inside the vault. False when the unit
        /// is not listed or not the tribe's, or nobody is listed.
        /// </summary>
        public bool SelectAmong(TribeId tribe, ReadOnlySpan<EntityId> members, EntityId unit, SelectionMode mode)
        {
            if (tribe.IsNeutral || mode > SelectionMode.Toggle)
            {
                return false;
            }

            EntityPool<UnitData> units = _entities.Units;
            if (!unit.IsNone)
            {
                if (unit.Kind != EntityKind.Unit || !units.IsAlive(unit) || members.IndexOf(unit) < 0)
                {
                    return false;
                }

                ref UnitData data = ref units.Get(unit);
                if (data.Owner != tribe)
                {
                    return false;
                }

                if (mode == SelectionMode.Replace)
                {
                    DeselectAll(tribe, unit.Index);
                }

                data.Selected = mode != SelectionMode.Toggle || !data.Selected;
                Changed(tribe);
                return true;
            }

            bool any = false;
            for (int i = 0; i < members.Length; i++)
            {
                if (members[i].Kind == EntityKind.Unit && units.IsAlive(members[i]))
                {
                    ref UnitData data = ref units.Get(members[i]);
                    if (data.Owner == tribe)
                    {
                        data.Selected = mode != SelectionMode.Toggle;
                        any = true;
                    }
                }
            }

            if (any)
            {
                Changed(tribe);
            }

            return any;
        }

        /// <summary>
        /// Selects the riders of <paramref name="vehicle"/> that <paramref name="tribe"/> may select (a click on the vehicle, plan
        /// F12.1.3): Replace, Add or Toggle (deselects them all when any is selected). False when none is.
        /// </summary>
        public bool SelectVehicle(TribeId tribe, EntityId vehicle, SelectionMode mode)
        {
            if (tribe.IsNeutral || mode > SelectionMode.Toggle || _crew == null || vehicle.Kind != EntityKind.Vehicle
                || !_entities.Vehicles.IsAlive(vehicle))
            {
                return false;
            }

            for (int seat = 0; seat < _crew.MaxSeats; seat++)
            {
                EntityId rider = _crew.At(vehicle.Index, seat);
                if (!rider.IsNone && IsSelectableSlot(rider.Index, tribe))
                {
                    bool selected = _entities.Units.ReadAtSlot(rider.Index).Selected;
                    return Select(tribe, rider, mode == SelectionMode.Toggle ? (selected ? SelectionMode.Toggle : SelectionMode.Add) : mode);
                }
            }

            return false;
        }

        /// <summary>Deselects one unit (it went into a building or is being released); bumps its tribe's version when it was selected.</summary>
        public void Deselect(ref UnitData unit)
        {
            if (!unit.Selected)
            {
                return;
            }

            unit.Selected = false;
            if (!unit.Owner.IsNeutral)
            {
                Changed(unit.Owner);
            }
        }

        /// <summary>
        /// Deselects a unit and takes it out of its command groups (it died, plan F10.5); bumps its tribe's version when
        /// anything changed.
        /// </summary>
        public void Forget(ref UnitData unit)
        {
            bool changed = unit.Selected || unit.Groups.Bits != 0;
            unit.Selected = false;
            unit.Groups = CommandGroupMask.None;
            if (changed && !unit.Owner.IsNeutral)
            {
                Changed(unit.Owner);
            }
        }

        /// <summary>Adds the per-tribe versions to a state hash (the flags themselves are hashed with the units).</summary>
        public void AppendTo(ref StateHasher hasher)
        {
            for (int raw = 1; raw < TribeSlots; raw++)
            {
                hasher.Add(_versions[raw]);
            }
        }

        // Marks the other riders of the vehicle of the marked unit in slot that the tribe may select; returns how many more.
        private int MarkCompanions(int slot, TribeId tribe)
        {
            ref readonly UnitData unit = ref _entities.Units.ReadAtSlot(slot);
            if (_crew == null || !unit.InVehicle)
            {
                return 0;
            }

            int added = 0;
            for (int seat = 0; seat < _crew.MaxSeats; seat++)
            {
                EntityId other = _crew.At(unit.Inside.Index, seat);
                if (!other.IsNone && !_marks[other.Index] && IsSelectableSlot(other.Index, tribe))
                {
                    _marks[other.Index] = true;
                    added++;
                }
            }

            return added;
        }

        // Gives the other selectable riders of the vehicle of the unit in slot the flag selected; true when any flag changed.
        private bool SetCompanions(int slot, TribeId tribe, bool selected)
        {
            EntityPool<UnitData> units = _entities.Units;
            ref readonly UnitData unit = ref units.ReadAtSlot(slot);
            if (_crew == null || !unit.InVehicle)
            {
                return false;
            }

            bool changed = false;
            for (int seat = 0; seat < _crew.MaxSeats; seat++)
            {
                EntityId other = _crew.At(unit.Inside.Index, seat);
                if (!other.IsNone && other.Index != slot && IsSelectableSlot(other.Index, tribe))
                {
                    ref UnitData data = ref units.AtSlot(other.Index);
                    changed |= data.Selected != selected;
                    data.Selected = selected;
                }
            }

            return changed;
        }

        // inside: an occupant may be picked too (the shaman's portrait, the followers page); otherwise occupants cannot be (F9.9, D13).
        private bool IsSelectableSlot(int slot, TribeId tribe, bool inside = false)
        {
            EntityPool<UnitData> units = _entities.Units;
            ref readonly UnitData unit = ref units.ReadAtSlot(slot);
            return unit.Owner == tribe && units.IsAliveSlot(slot) && !units.IsDestroyRequested(units.IdAt(slot))
                && _entities.Definitions.Unit(unit.Definition).Selectable && (inside || !unit.InBuilding) // riders can (F12, D3)
                && LifeMachine.CanTakeOrders(in unit) // dying, a corpse, a soul or out of life in the air: the original's "unselectable" flag (state 3)
                && !Behaviours.Activities.WorshipActivity.IsSealed(in unit) // in the vault's sequence (F12.5.5)
                && !Behaviours.Activities.MoveSiteActivity.IsMaking(in unit) // making her reincarnation site
                && !Behaviours.Activities.ArmageddonReadyActivity.IsMustered(in unit); // Armageddon's unseen muster (the original: deselected)
        }

        // Deselects the tribe's selected units except the one in slot keep (−1: none kept). Does not bump the version.
        private int DeselectAll(TribeId tribe, int keep)
        {
            int cleared = 0;
            EntityPool<UnitData> units = _entities.Units;
            foreach (int slot in units.Slots)
            {
                ref UnitData unit = ref units.AtSlot(slot);
                if (unit.Selected && unit.Owner == tribe && slot != keep)
                {
                    unit.Selected = false;
                    cleared++;
                }
            }

            return cleared;
        }

        // Makes the selection follow the marks (Replace: exactly the marks; Add: the marks join it) and clears the marks.
        private int ApplyMarks(TribeId tribe, int found, SelectionMode mode)
        {
            if (found == 0)
            {
                return 0;
            }

            bool changed = false;
            EntityPool<UnitData> units = _entities.Units;
            foreach (int slot in units.Slots)
            {
                ref UnitData unit = ref units.AtSlot(slot);
                bool marked = _marks[slot];
                _marks[slot] = false;
                if (unit.Owner != tribe)
                {
                    continue;
                }

                bool wanted = marked || (mode == SelectionMode.Add && unit.Selected);
                if (wanted != unit.Selected)
                {
                    unit.Selected = wanted;
                    changed = true;
                }
            }

            if (changed)
            {
                Changed(tribe);
            }

            return found;
        }

        private void EnsureMarks()
        {
            int capacity = _entities.Units.Capacity;
            if (_marks.Length < capacity)
            {
                _marks = new bool[capacity];
            }
        }

        private void Changed(TribeId tribe)
        {
            int raw = tribe.Raw;
            _versions[raw]++;
            if (_events == null)
            {
                return;
            }

            long tick = _clock.Tick;
            if (_eventTick[raw] != tick)
            {
                _eventTick[raw] = tick;
                _events.Emit(SelectionChangedEvent.Create(tick, tribe, _versions[raw]));
            }
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.AddArray(_versions);
            writer.AddArray(_countValue);
            writer.AddArray(_countVersion);
            writer.AddArray(_countTick);
            writer.AddArray(_eventTick);
            writer.AddArray(_marks);
            // not saved, fixed at build: Rules
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            reader.ReadArray(_versions.AsSpan());
            reader.ReadArray(_countValue.AsSpan());
            reader.ReadArray(_countVersion.AsSpan());
            reader.ReadArray(_countTick.AsSpan());
            reader.ReadArray(_eventTick.AsSpan());
            reader.ReadArray(ref _marks, 1 << 24);
        }
    }
}
