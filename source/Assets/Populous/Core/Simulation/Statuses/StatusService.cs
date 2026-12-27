using System;
using Populous.Core.Identity;
using Populous.Simulation.Effects;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Pieces;

namespace Populous.Simulation.Statuses
{
    /// <summary>
    /// Applies and removes statuses on units (plan F10.4): the stacking rule, the four slots (a fifth status replaces the one
    /// ending first), the cached modifier mask, owner overrides through <see cref="Units.UnitOwnership"/> and the end actions.
    /// </summary>
    public sealed class StatusService
    {
        private readonly World _world;

        internal StatusService(World world)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
        }

        private PieceContent Content => _world.Definitions.Content;

        /// <summary>
        /// Puts status <paramref name="status"/> on <paramref name="unit"/> for its turns (or <paramref name="turns"/> when 0 or
        /// more), applied by <paramref name="source"/>. False when the unit is gone or the stacking rule ignores it.
        /// </summary>
        public bool Apply(EntityId unit, int status, TribeId source, int turns = -1)
        {
            if (!_world.Entities.Units.IsAlive(unit) || (uint)status >= (uint)Content.Statuses.Count)
            {
                return false;
            }

            CompiledStatus compiled = Content.Statuses[status];
            int duration = turns >= 0 ? turns : compiled.Turns;
            int endTurn = duration == 0 ? 0 : (int)Math.Min(int.MaxValue, Turn + duration);
            ref UnitData data = ref _world.Entities.Units.Get(unit);
            DefinitionIndex index = DefinitionIndex.FromInt(status);
            int slot = data.Statuses.IndexOf(index);
            if (slot >= 0)
            {
                switch (compiled.Stacking)
                {
                    case Data.Definitions.StatusStackingRule.Ignore:
                        return false;
                    case Data.Definitions.StatusStackingRule.Refresh:
                        StatusSlots.At(ref data.Statuses, slot).EndTurn = endTurn;
                        StatusSlots.At(ref data.Statuses, slot).Source = source;
                        Emit(EffectEvents.StatusApplied, unit, status, source);
                        return true;
                    default:
                        End(unit, slot, true);
                        data = ref _world.Entities.Units.Get(unit);
                        break;
                }
            }

            slot = FreeSlot(ref data.Statuses);
            if (slot < 0)
            {
                slot = SoonestEnding(ref data.Statuses);
                End(unit, slot, true);
                data = ref _world.Entities.Units.Get(unit);
            }

            ref StatusSlot target = ref StatusSlots.At(ref data.Statuses, slot);
            target.StatusPlusOne = (ushort)(status + 1);
            target.EndTurn = endTurn;
            target.Source = source;
            target.SavedOwner = data.Owner;
            data.Statuses.Mask |= compiled.Mask;
            if ((compiled.Mask & (1u << (int)StatusModifierKind.OwnerOverride)) != 0 && data.Owner != source)
            {
                _world.Ownership.Override(unit, source);
            }

            Emit(EffectEvents.StatusApplied, unit, status, source);
            return true;
        }

        /// <summary>Ends <paramref name="status"/> on <paramref name="unit"/> now, with its end actions. False when it had none.</summary>
        public bool Remove(EntityId unit, int status)
        {
            if (!_world.Entities.Units.IsAlive(unit))
            {
                return false;
            }

            int slot = _world.Entities.Units.Get(unit).Statuses.IndexOf(DefinitionIndex.FromInt(status));
            if (slot < 0)
            {
                return false;
            }

            End(unit, slot, true);
            return true;
        }

        /// <summary>True when the unit has status <paramref name="status"/>.</summary>
        public static bool HasStatus(in UnitData unit, int status) => unit.Statuses.IndexOf(DefinitionIndex.FromInt(status)) >= 0;

        /// <summary>True when an active status of the unit carries a modifier of <paramref name="kind"/>.</summary>
        public static bool Has(in UnitData unit, StatusModifierKind kind) => unit.Statuses.Has(kind);

        /// <summary>The combined percent of <paramref name="kind"/> over the unit's statuses (100 = unchanged).</summary>
        public int Percent(in UnitData unit, StatusModifierKind kind)
        {
            if (!unit.Statuses.Has(kind))
            {
                return 100;
            }

            long percent = 100;
            for (int i = 0; i < StatusSlots.Capacity; i++)
            {
                StatusSlot slot = Slot(in unit.Statuses, i);
                if (slot.IsSet)
                {
                    CompiledStatus compiled = Content.Statuses[slot.Status.Value];
                    if ((compiled.Mask & (1u << (int)kind)) != 0)
                    {
                        percent = percent * compiled.Percents[(int)kind] / 100;
                    }
                }
            }

            return (int)Math.Min(int.MaxValue, percent);
        }

        /// <summary>The tags of the unit's statuses with a modifier of <paramref name="kind"/> (rebound or immune).</summary>
        public uint Tags(in UnitData unit, StatusModifierKind kind)
        {
            if (!unit.Statuses.Has(kind))
            {
                return 0;
            }

            uint tags = 0;
            for (int i = 0; i < StatusSlots.Capacity; i++)
            {
                StatusSlot slot = Slot(in unit.Statuses, i);
                if (slot.IsSet)
                {
                    CompiledStatus compiled = Content.Statuses[slot.Status.Value];
                    tags |= kind == StatusModifierKind.ReboundTags ? compiled.ReboundTags : kind == StatusModifierKind.ImmuneTags ? compiled.ImmuneTags : 0;
                }
            }

            return tags;
        }

        /// <summary>Ends the statuses of <paramref name="unit"/> whose time is up (the status system, once per turn).</summary>
        internal void Expire(EntityId unit, long turn)
        {
            for (int i = 0; i < StatusSlots.Capacity; i++)
            {
                StatusSlot slot = StatusSlots.At(ref _world.Entities.Units.Get(unit).Statuses, i);
                if (slot.IsSet && slot.EndTurn != 0 && slot.EndTurn <= turn)
                {
                    End(unit, i, true);
                    if (!_world.Entities.Units.IsAlive(unit))
                    {
                        return;
                    }
                }
            }
        }

        /// <summary>
        /// Shortens every status that gives <paramref name="unit"/> to another tribe (hypnotism) to at most
        /// <paramref name="turns"/> more turns.
        /// </summary>
        internal void EndOverrideWithin(EntityId unit, int turns)
        {
            ref UnitData data = ref _world.Entities.Units.Get(unit);
            if (!data.Statuses.Has(StatusModifierKind.OwnerOverride))
            {
                return;
            }

            int end = (int)Math.Min(int.MaxValue, Turn + turns);
            for (int i = 0; i < StatusSlots.Capacity; i++)
            {
                ref StatusSlot slot = ref StatusSlots.At(ref data.Statuses, i);
                if (slot.IsSet && (Content.Statuses[slot.Status.Value].Mask & (1u << (int)StatusModifierKind.OwnerOverride)) != 0
                    && (slot.EndTurn == 0 || slot.EndTurn > end))
                {
                    slot.EndTurn = end;
                }
            }
        }

        /// <summary>
        /// A dying unit held by another tribe's status goes back to the tribe it had (Flags2 0x4000), so its soul is its own
        /// tribe's.
        /// </summary>
        internal void RestoreOwnerAtDeath(EntityId unit)
        {
            ref UnitData data = ref _world.Entities.Units.Get(unit);
            for (int i = 0; i < StatusSlots.Capacity; i++)
            {
                StatusSlot slot = Slot(in data.Statuses, i);
                if (slot.IsSet && (Content.Statuses[slot.Status.Value].Mask & (1u << (int)StatusModifierKind.OwnerOverride)) != 0
                    && data.Owner != slot.SavedOwner)
                {
                    _world.Ownership.Restore(unit, slot.SavedOwner);
                    return;
                }
            }
        }

        /// <summary>Clears every status without end actions (a unit that dies or is released).</summary>
        internal void ClearAll(ref UnitData unit) => unit.Statuses = default;

        private long Turn => _world.Tick / _world.ActivityTicksPerTurn;

        private void End(EntityId unit, int slotIndex, bool runEndActions)
        {
            ref UnitData data = ref _world.Entities.Units.Get(unit);
            StatusSlot slot = StatusSlots.At(ref data.Statuses, slotIndex);
            if (!slot.IsSet)
            {
                return;
            }

            CompiledStatus compiled = Content.Statuses[slot.Status.Value];
            StatusSlots.At(ref data.Statuses, slotIndex) = default;
            data.Statuses.Mask = MaskOf(in data.Statuses);
            if ((compiled.Mask & (1u << (int)StatusModifierKind.OwnerOverride)) != 0 && data.Owner != slot.SavedOwner)
            {
                _world.Ownership.Restore(unit, slot.SavedOwner);
            }

            Emit(EffectEvents.StatusExpired, unit, slot.Status.Value, slot.Source);
            if (runEndActions && compiled.EndActions >= 0)
            {
                ref UnitData after = ref _world.Entities.Units.Get(unit);
                _world.EffectServices.RunActionsOnUnit(compiled.EndActions, unit, after.Transform.Position, slot.Source);
            }
        }

        private uint MaskOf(in StatusSlots slots)
        {
            uint mask = 0;
            for (int i = 0; i < StatusSlots.Capacity; i++)
            {
                StatusSlot slot = Slot(in slots, i);
                if (slot.IsSet)
                {
                    mask |= Content.Statuses[slot.Status.Value].Mask;
                }
            }

            return mask;
        }

        private static StatusSlot Slot(in StatusSlots slots, int index)
        {
            switch (index)
            {
                case 0:
                    return slots.S0;
                case 1:
                    return slots.S1;
                case 2:
                    return slots.S2;
                default:
                    return slots.S3;
            }
        }

        private static int FreeSlot(ref StatusSlots slots)
        {
            for (int i = 0; i < StatusSlots.Capacity; i++)
            {
                if (!StatusSlots.At(ref slots, i).IsSet)
                {
                    return i;
                }
            }

            return -1;
        }

        // The slot ending first; a status without end counts as ending last; ties go to the lowest slot.
        private static int SoonestEnding(ref StatusSlots slots)
        {
            int best = 0;
            long bestEnd = long.MaxValue;
            for (int i = 0; i < StatusSlots.Capacity; i++)
            {
                long end = StatusSlots.At(ref slots, i).EndTurn == 0 ? long.MaxValue - 1 : StatusSlots.At(ref slots, i).EndTurn;
                if (end < bestEnd)
                {
                    bestEnd = end;
                    best = i;
                }
            }

            return best;
        }

        private void Emit(SimEventKind kind, EntityId unit, int status, TribeId tribe) =>
            _world.Events?.Emit(new SimEvent(_world.Tick, kind, (long)unit.Raw, status, tribe.Raw, 0));
    }
}
