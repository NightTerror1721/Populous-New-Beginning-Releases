using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Combat;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Spells;
using Populous.Simulation.Tribes;
using Populous.Simulation.Units;
using Populous.Simulation.Worship;

namespace Populous.Spectator
{
    /// <summary>
    /// The match's numbers over time for the spectator (plan F19.7 P14): every tribe sampled every <see cref="SampleSeconds"/>
    /// of game time into a fixed table of <see cref="Capacity"/> samples (full: every other sample is dropped and the interval
    /// doubles, so any match length fits); casts, kills, losses and conversions counted from the events. Each sample also
    /// sets the hotspots' tribe factors (leader ×1.2, defeated ×0, §3.3) and feeds the swings: a population crash (−40 % in
    /// 60 s) and a lead change. Read only; nothing is hashed. No allocation after construction.
    /// </summary>
    public sealed class MatchStats : ISimEventListener
    {
        /// <summary>Samples kept.</summary>
        public const int Capacity = 720;

        /// <summary>Game seconds between two samples at the start.</summary>
        public const int SampleSeconds = 5;

        /// <summary>Game seconds a crash is measured over.</summary>
        public const int CrashSeconds = 60;

        /// <summary>A crash: people now at or under this ‰ of then.</summary>
        public const int CrashPerMille = 600;

        /// <summary>People a tribe needs for a crash to count.</summary>
        public const int CrashMinPeople = 10;

        /// <summary>Game seconds before a lead change counts (the start is not a race).</summary>
        public const int LeadAfterSeconds = 120;

        /// <summary>The leader's tribe factor (‰).</summary>
        public const int LeaderFactor = 1200;

        private const int Slots = TribeId.MaxTribes + 1;

        private readonly IWorldView _world;
        private readonly SpectatorFeed _feed;
        private readonly ITourStops _bases;
        private readonly TribeSample[] _samples = new TribeSample[Capacity * Slots];
        private readonly long[] _ticks = new long[Capacity];
        private readonly TribeSample[] _running = new TribeSample[Slots];
        private readonly long[] _crashAt = new long[Slots];
        private readonly TribeSample[] _row = new TribeSample[Slots];
        private readonly byte[] _state = new byte[Slots];
        private readonly bool[] _soldierTypes;
        private readonly bool[] _braveTypes;
        private readonly int _crash;
        private readonly int _lead;
        private readonly int _victory;
        private int _victoryTrigger = -2; // -2 not looked for, -1 none
        private readonly int _ticksPerSecond;
        private TribeId _leader;
        private TribeId _candidate;
        private bool _noneLeft;

        /// <summary>
        /// Stats of <paramref name="world"/>; swings go to <paramref name="feed"/> (null: none), at each tribe's base from
        /// <paramref name="bases"/> (null: <see cref="TribeTourStops"/>).
        /// </summary>
        public MatchStats(IWorldView world, SpectatorFeed feed = null, ITourStops bases = null)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
            _feed = feed;
            _bases = bases ?? new TribeTourStops(world);
            _ticksPerSecond = Math.Max(1, world.Rate.TicksPerSecond);
            IntervalTicks = SampleSeconds * _ticksPerSecond;
            IReadOnlyList<UnitDefinition> units = world.Definitions?.Source?.Units;
            int n = units?.Count ?? 0;
            _soldierTypes = new bool[n];
            _braveTypes = new bool[n];
            for (int i = 0; i < n; i++)
            {
                UnitRole role = units[i].Role;
                _braveTypes[i] = role == UnitRole.Brave;
                _soldierTypes[i] = role == UnitRole.Warrior || role == UnitRole.Firewarrior || role == UnitRole.Preacher || role == UnitRole.Spy;
            }

            _crash = feed != null ? feed.Hotspots.Catalog.IndexOf(InterestKinds.PopulationCrash) : -1;
            _lead = feed != null ? feed.Hotspots.Catalog.IndexOf(InterestKinds.LeadChange) : -1;
            _victory = feed != null ? feed.Hotspots.Catalog.IndexOf(InterestKinds.VictorySite) : -1;
            for (int i = 0; i < Slots; i++)
            {
                _crashAt[i] = long.MinValue / 2;
            }
        }

        /// <summary>Samples taken (at most <see cref="Capacity"/>).</summary>
        public int Count { get; private set; }

        /// <summary>Game ticks between two samples now.</summary>
        public int IntervalTicks { get; private set; }

        /// <summary>Changes whenever a sample is taken (redraw).</summary>
        public int Version { get; private set; }

        /// <summary>The tribe that won (tribe.won), or neutral.</summary>
        public TribeId Winner { get; private set; }

        /// <summary>The match is over: a tribe won, or no tribe is left in play.</summary>
        public bool Over => !Winner.IsNeutral || _noneLeft;

        /// <summary>A number that changes whenever a counter (spells, kills, losses, converted) moves.</summary>
        public int CounterVersion { get; private set; }

        /// <summary>Game tick of the win, or −1.</summary>
        public long WonTick { get; private set; } = -1;

        /// <summary>The leader at the last sample, or neutral.</summary>
        public TribeId Leader => _leader;

        /// <summary>Game ticks per second of the match.</summary>
        public int TicksPerSecond => _ticksPerSecond;

        /// <summary>Game tick of sample <paramref name="sample"/>.</summary>
        public long TickAt(int sample) => _ticks[sample];

        /// <summary>Tribe <paramref name="tribe"/>'s numbers at sample <paramref name="sample"/>.</summary>
        public ref readonly TribeSample At(int sample, TribeId tribe) => ref _samples[(sample * Slots) + Slot(tribe)];

        /// <summary>Tribe <paramref name="tribe"/>'s numbers now: the last sample with the counters up to date.</summary>
        public TribeSample Now(TribeId tribe)
        {
            int slot = Slot(tribe);
            TribeSample s = Count > 0 ? _samples[((Count - 1) * Slots) + slot] : default;
            TribeSample r = _running[slot];
            s.Spells = r.Spells;
            s.Kills = r.Kills;
            s.Losses = r.Losses;
            s.Converts = r.Converts;
            return s;
        }

        /// <summary>Takes a sample when the interval went by (call each frame); true when it did.</summary>
        public bool Sample()
        {
            long tick = _world.Tick;
            if (Over || (Count > 0 && tick - _ticks[Count - 1] < IntervalTicks))
            {
                return false; // after the win the numbers are the end's
            }

            Record(tick);
            return true;
        }

        // Reads the world into a sample at `tick`.
        private void Record(long tick)
        {
            if (Count > 0 && tick <= _ticks[Count - 1])
            {
                return;
            }

            Array.Clear(_row, 0, Slots);
            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                ref readonly TribeEconomyState economy = ref _world.Tribes[TribeId.FromRaw(raw)];
                ref TribeSample s = ref _row[raw];
                s.People = economy.People;
                s.Buildings = economy.Buildings;
                s.Mana = economy.Mana;
                _state[raw] = Out;
                if (economy.Defeated)
                {
                    _state[raw] = Defeated;
                }
                else if (economy.InPlay)
                {
                    _state[raw] = Playing;
                }
            }

            CountUnits();
            Record(tick, _row, _state);
            VictorySite();
        }

        /// <summary>Share of the victory gargoyle's worship from which the director is drawn to it (plan F19.6 §9.4).</summary>
        public const int VictoryFocusPercent = 50;

        // The victory gargoyle (plan F19.6 §9.4): while a tribe has done VictoryFocusPercent or more of its worship, every
        // sample adds interest at the gargoyle for the leading tribe, so the director keeps going there.
        private void VictorySite()
        {
            if (_victory < 0)
            {
                return;
            }

            if (_victoryTrigger == -2)
            {
                _victoryTrigger = WorshipSites.FindWinMatch(_world);
            }

            if (_victoryTrigger < 0)
            {
                return;
            }

            TribeId leader = WorshipSites.Leader(_world, _victoryTrigger, out int percent);
            if (leader.IsNeutral || percent < VictoryFocusPercent)
            {
                return;
            }

            EntityId site = _world.SiteBindings != null ? _world.SiteBindings.SiteOf(_victoryTrigger) : EntityId.None;
            if (site.IsNone || _world.Entities == null || !_world.Entities.Scenery.TryRead(site, out int slot))
            {
                return;
            }

            WorldCoord at = _world.Entities.Scenery.Read(slot).Transform.Position;
            int points = _feed.Hotspots.Catalog.Kinds[_victory].Weight * percent / 100; // more as it nears the win
            _feed.Add(new InterestEvent(_victory, at, points, leader, TribeId.Neutral, site));
        }

        /// <summary>A tribe out of the match (not in play).</summary>
        internal const byte Out = 0;

        /// <summary>A tribe in play.</summary>
        internal const byte Playing = 1;

        /// <summary>A defeated tribe.</summary>
        internal const byte Defeated = 2;

        /// <summary>
        /// Stores a sample at <paramref name="tick"/>: <paramref name="rows"/> by tribe raw (people, braves, soldiers, buildings,
        /// mana; the counters are taken from the events), <paramref name="states"/> by tribe raw (<see cref="Out"/>,
        /// <see cref="Playing"/>, <see cref="Defeated"/>); then weighs the tribes and looks for swings.
        /// </summary>
        internal void Record(long tick, TribeSample[] rows, byte[] states)
        {
            if (Count == Capacity)
            {
                Compact();
            }

            int row = Count * Slots;
            for (int raw = 0; raw < Slots; raw++)
            {
                TribeSample s = _running[raw];
                s.People = rows[raw].People;
                s.Braves = rows[raw].Braves;
                s.Soldiers = rows[raw].Soldiers;
                s.Buildings = rows[raw].Buildings;
                s.Mana = rows[raw].Mana;
                _samples[row + raw] = s;
            }

            _ticks[Count] = tick;
            Count++;
            Version++;
            Weigh(tick, row, states);
        }

        /// <inheritdoc />
        public void OnEvents(ReadOnlySpan<SimEvent> events)
        {
            for (int i = 0; i < events.Length; i++)
            {
                ref readonly SimEvent e = ref events[i];
                ushort kind = e.Kind.Value;
                if (kind == Casting.Cast.Value)
                {
                    _running[Slot(WorldLookup.Tribe(e.A))].Spells++;
                    CounterVersion++;
                }
                else if (kind == EffectEvents.UnitDied.Value)
                {
                    OnDied(in e); // A unit, B death, C source tribe
                }
                else if (kind == EffectEvents.UnitConverted.Value)
                {
                    OnConverted(in e); // every change of tribe (preachers, spells, scripts): A unit, B from, C to
                }
                else if (kind == CombatEvents.TribeWon.Value && Winner.IsNeutral)
                {
                    Winner = WorldLookup.Tribe(e.A);
                    WonTick = e.Tick;
                    Record(e.Tick); // the last sample is the end: the summary's clock and graph stop there
                }
            }
        }

        private static int Slot(TribeId tribe) => tribe.Raw <= TribeId.MaxTribes ? tribe.Raw : 0;

        private void OnConverted(in SimEvent e)
        {
            TribeId from = WorldLookup.Tribe(e.B);
            TribeId to = WorldLookup.Tribe(e.C);
            if (!to.IsNeutral && to != from)
            {
                _running[Slot(to)].Converts++;
                CounterVersion++;
            }
        }

        private void OnDied(in SimEvent e)
        {
            TribeId victim = WorldLookup.Tribe(EffectEvents.DiedOwner(in e)); // from the event: an instant death is already gone
            TribeId killer = WorldLookup.Tribe(e.C);
            if (victim.IsNeutral)
            {
                return;
            }

            _running[Slot(victim)].Losses++;
            CounterVersion++;
            if (!killer.IsNeutral && killer != victim)
            {
                _running[Slot(killer)].Kills++;
            }
        }

        private void CountUnits()
        {
            IEntityView entities = _world.Entities;
            if (entities == null)
            {
                return;
            }

            EntityPoolView<UnitData> units = entities.Units;
            int high = units.HighWater;
            for (int slot = 0; slot < high; slot++)
            {
                if (!units.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly UnitData unit = ref units.Read(slot);
                int type = unit.Definition.Value;
                if (unit.Life != UnitLife.Alive || unit.Owner.IsNeutral || unit.Owner.Raw > TribeId.MaxTribes || (uint)type >= (uint)_braveTypes.Length)
                {
                    continue;
                }

                if (_braveTypes[type])
                {
                    _row[unit.Owner.Raw].Braves++;
                }
                else if (_soldierTypes[type])
                {
                    _row[unit.Owner.Raw].Soldiers++;
                }
            }
        }

        // Every other sample out (the start kept), the interval doubled: the whole match always fits.
        private void Compact()
        {
            int half = Capacity / 2;
            for (int i = 0; i < half; i++)
            {
                _ticks[i] = _ticks[2 * i];
                Array.Copy(_samples, 2 * i * Slots, _samples, i * Slots, Slots);
            }

            Count = half;
            IntervalTicks *= 2;
        }

        // The tribe factors and the swings after a sample.
        private void Weigh(long tick, int row, byte[] states)
        {
            TribeId leader = TribeId.Neutral;
            int best = 0;
            int playing = 0;
            int fallen = 0;
            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                if (states[raw] == Defeated)
                {
                    fallen++;
                }

                if (states[raw] != Playing)
                {
                    continue;
                }

                playing++;

                TribeId tribe = TribeId.FromRaw(raw);
                int strength = _samples[row + raw].Strength;
                if (strength > best)
                {
                    best = strength;
                    leader = tribe;
                }

                Crash(tribe, tick);
            }

            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                TribeId tribe = TribeId.FromRaw(raw);
                int factor = 1000;
                if (states[raw] == Defeated)
                {
                    factor = 0;
                }
                else if (tribe == leader)
                {
                    factor = LeaderFactor;
                }

                _feed?.Hotspots.SetTribeFactor(tribe, factor);
            }

            _noneLeft = playing == 0 && fallen > 0;
            Lead(leader, tick);
        }

        private void Crash(TribeId tribe, long tick)
        {
            int then = SampleBefore(tick - ((long)CrashSeconds * _ticksPerSecond));
            if (_crash < 0 || then < 0 || tick - _crashAt[tribe.Raw] < (long)CrashSeconds * _ticksPerSecond)
            {
                return;
            }

            int before = At(then, tribe).People;
            int now = At(Count - 1, tribe).People;
            if (before < CrashMinPeople || (long)now * 1000 > (long)before * CrashPerMille)
            {
                return;
            }

            _crashAt[tribe.Raw] = tick;
            Post(_crash, tribe, TribeId.Neutral);
        }

        // The leader counts once it held two samples running, after the opening, and only when it took over from another.
        private void Lead(TribeId leader, long tick)
        {
            TribeId candidate = _candidate;
            _candidate = leader;
            if (leader.IsNeutral || leader != candidate || leader == _leader)
            {
                return;
            }

            TribeId before = _leader;
            _leader = leader;
            bool opening = Count == 0 || tick - _ticks[0] < (long)LeadAfterSeconds * _ticksPerSecond;
            if (_lead >= 0 && !before.IsNeutral && !opening)
            {
                Post(_lead, leader, before);
            }
        }

        // The newest sample at or before `tick`, or -1.
        private int SampleBefore(long tick)
        {
            for (int i = Count - 1; i >= 0; i--)
            {
                if (_ticks[i] <= tick)
                {
                    return i;
                }
            }

            return -1;
        }

        private void Post(int kind, TribeId tribe, TribeId other)
        {
            if (!_bases.TryGetStop(tribe, out WorldCoord at))
            {
                return;
            }

            int points = _feed.Hotspots.Catalog.Kinds[kind].Weight;
            var e = new InterestEvent(kind, at, points, tribe, other, EntityId.None);
            _feed.Add(in e);
        }
    }
}
