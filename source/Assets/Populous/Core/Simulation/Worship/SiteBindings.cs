using System;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Simulation.Triggers;

namespace Populous.Simulation.Worship
{
    /// <summary>
    /// The worship sites bound to the level's triggers (plan F12.5, D1): one <see cref="SiteRuntime"/> per trigger (none when
    /// the trigger has no site) and the people of each tribe counted at each site this turn, filled by the
    /// <see cref="WorshipSiteSystem"/> before the triggers run.
    /// </summary>
    public sealed class SiteBindings : IStateHashable, ISiteBindingsView
    {
        private const int Stride = TribeId.MaxTribes + 1;

        private readonly SiteRuntime[] _sites;
        private readonly int[] _people;
        private readonly int[] _shamans;

        /// <summary>The bindings of <paramref name="triggers"/> (each trigger's compiled site).</summary>
        public SiteBindings(TriggerTable triggers)
        {
            if (triggers == null)
            {
                throw new ArgumentNullException(nameof(triggers));
            }

            _sites = new SiteRuntime[triggers.Count];
            _people = new int[triggers.Count * Stride];
            _shamans = new int[triggers.Count * Stride];
            for (int i = 0; i < _sites.Length; i++)
            {
                _sites[i] = new SiteRuntime { Site = triggers[i].Site, State = SiteState.Idle };
            }
        }

        /// <summary>No triggers.</summary>
        public static SiteBindings Empty { get; } = new SiteBindings(TriggerTable.Empty);

        /// <summary>Triggers (bound or not).</summary>
        public int Count => _sites.Length;

        /// <summary>The site of trigger <paramref name="trigger"/>, or none.</summary>
        public EntityId SiteOf(int trigger) => (uint)trigger < (uint)_sites.Length ? _sites[trigger].Site : EntityId.None;

        /// <summary>The run-time state of trigger <paramref name="trigger"/>'s site.</summary>
        public ref SiteRuntime Runtime(int trigger) => ref _sites[trigger];

        /// <summary>The trigger bound to <paramref name="site"/>, or −1 (sites are few: a scan).</summary>
        public int TriggerOf(EntityId site)
        {
            if (site.IsNone)
            {
                return -1;
            }

            for (int i = 0; i < _sites.Length; i++)
            {
                if (_sites[i].Site == site)
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>People of <paramref name="tribe"/> counted at trigger <paramref name="trigger"/>'s site this turn (only shamans when <paramref name="shamansOnly"/>).</summary>
        public int Counted(int trigger, TribeId tribe, bool shamansOnly) =>
            (uint)trigger < (uint)_sites.Length ? (shamansOnly ? _shamans : _people)[(trigger * Stride) + tribe.Raw] : 0;

        /// <summary>Forgets this turn's counts.</summary>
        internal void ClearCounts()
        {
            Array.Clear(_people, 0, _people.Length);
            Array.Clear(_shamans, 0, _shamans.Length);
        }

        /// <summary>Counts one person of <paramref name="tribe"/> at trigger <paramref name="trigger"/>'s site.</summary>
        internal void AddWorshipper(int trigger, TribeId tribe, bool shaman)
        {
            int at = (trigger * Stride) + tribe.Raw;
            _people[at]++;
            if (shaman)
            {
                _shamans[at]++;
            }
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(_sites.Length);
            for (int i = 0; i < _sites.Length; i++)
            {
                _sites[i].AppendTo(ref hasher);
            }

            hasher.Add(new ReadOnlySpan<int>(_people));
            hasher.Add(new ReadOnlySpan<int>(_shamans));
        }

        /// <inheritdoc />
        ref readonly SiteRuntime ISiteBindingsView.Runtime(int trigger) => ref Runtime(trigger);

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.Add(_sites.Length);
            for (int i = 0; i < _sites.Length; i++)
            {
                _sites[i].WriteState(writer);
            }

            writer.AddArray(_people);
            writer.AddArray(_shamans);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            reader.ExpectCount(_sites.Length);
            for (int i = 0; i < _sites.Length; i++)
            {
                _sites[i].ReadState(reader);
            }

            reader.ReadArray(_people.AsSpan());
            reader.ReadArray(_shamans.AsSpan());
        }
    }
}
