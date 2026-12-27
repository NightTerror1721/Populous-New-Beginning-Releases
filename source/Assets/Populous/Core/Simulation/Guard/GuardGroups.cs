using System;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Randomness;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Data.Definitions;

namespace Populous.Simulation.Guard
{
    /// <summary>
    /// The guard rings of a match (plan F9.14, D25): one <see cref="GuardGroup"/> per guarded cell and tribe, created when
    /// the first guard arrives and freed when an update finds none. Guards keep the index + 1 of their group. Hashed.
    /// </summary>
    public sealed class GuardGroups : IStateHashable, IGuardGroupsView
    {
        /// <summary>Most slots on a ring (in the original: 100); more guards share them.</summary>
        public const int MaxSlots = 100;

        /// <summary>Fewest guards that pass a wave round (more than 5).</summary>
        public const int WaveGuards = 6;

        /// <summary>Fewest guards that close in (more than 3).</summary>
        public const int ShrinkGuards = 4;

        /// <summary>Turns between two guards' hops in a wave.</summary>
        public const int WaveTurns = 2;

        private GuardGroup[] _groups = new GuardGroup[16];

        /// <summary>Groups over <paramref name="rules"/>.</summary>
        public GuardGroups(GuardRules rules)
        {
            Rules = rules ?? throw new ArgumentNullException(nameof(rules));
        }

        /// <summary>The rules.</summary>
        public GuardRules Rules { get; }

        /// <summary>Slots in use or free (the highest index + 1 bound).</summary>
        public int Capacity => _groups.Length;

        /// <summary>True while a group is in use.</summary>
        public bool AnyActive
        {
            get
            {
                for (int i = 0; i < _groups.Length; i++)
                {
                    if (_groups[i].Active)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        /// <summary>The group at <paramref name="index"/>.</summary>
        public ref GuardGroup this[int index] => ref _groups[index];

        /// <summary>The active group of <paramref name="tribe"/> at <paramref name="point"/>, or −1.</summary>
        public int Find(CellCoord point, TribeId tribe)
        {
            for (int i = 0; i < _groups.Length; i++)
            {
                if (_groups[i].Active && _groups[i].Tribe == tribe && _groups[i].Point == point)
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>The group of <paramref name="tribe"/> at <paramref name="point"/>, made at full radius when there is none.</summary>
        public int GetOrAdd(CellCoord point, TribeId tribe)
        {
            int found = Find(point, tribe);
            if (found >= 0)
            {
                return found;
            }

            int free = -1;
            for (int i = 0; i < _groups.Length && free < 0; i++)
            {
                if (!_groups[i].Active)
                {
                    free = i;
                }
            }

            if (free < 0)
            {
                free = _groups.Length;
                Array.Resize(ref _groups, _groups.Length * 2);
            }

            _groups[free] = new GuardGroup
            {
                Active = true,
                Point = point,
                Tribe = tribe,
                Radius = (short)Rules.RingMax,
                Phase = GuardGroup.Holding,
            };
            return free;
        }

        /// <summary>
        /// One update of a group with <paramref name="guards"/> guards: it rests <c>ringHold</c> updates, then
        /// <paramref name="rng"/> picks: from <see cref="WaveGuards"/> guards 2 in 32 a wave, from <see cref="ShrinkGuards"/> 2
        /// in 32 (or a small group's wave) closing in to <c>ringMin</c> and back by <c>ringStep</c>, else a turn of
        /// <c>ringTurn</c> for <c>ringHold</c> updates; each ends in a turn, a turn in a rest. No guard frees it. True when the
        /// guards' places are to be looked at: always but in a rest.
        /// </summary>
        public bool Update(int index, int guards, SimRandom rng)
        {
            ref GuardGroup group = ref _groups[index];
            group.Guards = (short)Math.Min(guards, short.MaxValue);
            if (guards == 0)
            {
                group.Active = false;
                return false;
            }

            switch (group.Phase)
            {
                case GuardGroup.Holding:
                    if (++group.HoldTurns >= Rules.RingHold)
                    {
                        Begin(ref group, NextPhase(guards, rng.NextInt(32)));
                    }

                    return false;
                case GuardGroup.Shrinking:
                    Turn(ref group);
                    group.Radius = (short)Math.Max(Rules.RingMin, group.Radius - Rules.RingStep);
                    if (group.Radius <= Rules.RingMin)
                    {
                        Begin(ref group, GuardGroup.Growing);
                    }

                    return true;
                case GuardGroup.Growing:
                    Turn(ref group);
                    group.Radius = (short)Math.Min(Rules.RingMax, group.Radius + Rules.RingStep);
                    if (group.Radius >= Rules.RingMax)
                    {
                        Begin(ref group, GuardGroup.Turning);
                    }

                    return true;
                case GuardGroup.Wave:
                    if (WaveSlot(in group) > Math.Min(guards, MaxSlots))
                    {
                        Begin(ref group, GuardGroup.Turning);
                    }
                    else
                    {
                        group.HoldTurns++;
                    }

                    return true;
                default:
                    Turn(ref group);
                    if (++group.HoldTurns >= Rules.RingHold)
                    {
                        Begin(ref group, GuardGroup.Holding);
                    }

                    return true;
            }
        }

        /// <summary>The slot whose guard hops at the next update of a wave, or −1 when there is no wave.</summary>
        public static int WaveSlot(in GuardGroup group) => group.Phase == GuardGroup.Wave ? group.HoldTurns / WaveTurns : -1;

        private static byte NextPhase(int guards, int roll)
        {
            if (roll < 2 && guards >= WaveGuards)
            {
                return GuardGroup.Wave;
            }

            return roll < 4 && guards >= ShrinkGuards ? GuardGroup.Shrinking : GuardGroup.Turning;
        }

        private static void Begin(ref GuardGroup group, byte phase)
        {
            group.Phase = phase;
            group.HoldTurns = 0;
        }

        private void Turn(ref GuardGroup group) => group.Angle = (ushort)((group.Angle + Rules.RingTurn) & Angle.StepMask);

        /// <summary>
        /// Where slot <paramref name="slot"/> of the group's <c>Guards</c> is on open ground: on the ring around the cell centre, the
        /// slots spread evenly from the ring's angle (<see cref="GuardRing"/> draws it in beside obstacles).
        /// </summary>
        public WorldCoord SlotOf(int index, int slot, MapMetrics metrics) => SlotOf(index, slot, metrics, GuardRing.Open(_groups[index].Radius));

        internal WorldCoord SlotOf(int index, int slot, MapMetrics metrics, in GuardRing ring)
        {
            ref readonly GuardGroup group = ref _groups[index];
            Angle angle = Angle.FromSteps(group.Angle + ((slot % SlotsOf(group.Guards)) * (Angle.StepsPerTurn / SlotsOf(group.Guards))));
            return metrics.Wrap(metrics.CellCenter(group.Point) + ring.PointAt(angle));
        }

        /// <summary>The slots of a ring of <paramref name="guards"/>: one each, at most <see cref="MaxSlots"/> (guards share them then).</summary>
        internal static int SlotsOf(int guards) => Math.Max(1, Math.Min(MaxSlots, guards));

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(_groups.Length);
            for (int i = 0; i < _groups.Length; i++)
            {
                if (_groups[i].Active)
                {
                    hasher.Add(i);
                    _groups[i].AppendTo(ref hasher);
                }
            }
        }

        /// <inheritdoc />
        ref readonly GuardGroup IGuardGroupsView.this[int index] => ref this[index];

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.Add(_groups.Length);
            for (int i = 0; i < _groups.Length; i++)
            {
                _groups[i].WriteState(writer);
            }

        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            int groupsCount = reader.ReadCount(1 << 24);
            if (_groups.Length != groupsCount)
            {
                _groups = new GuardGroup[groupsCount];
            }

            for (int i = 0; i < _groups.Length; i++)
            {
                _groups[i].ReadState(reader);
            }

        }
    }
}
