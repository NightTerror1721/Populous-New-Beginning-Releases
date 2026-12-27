using System;
using Populous.Core.Identity;

namespace Populous.Spectator
{
    /// <summary>
    /// Reads the AI's squads through <see cref="IAiIntentView"/> about once a second (plan F19.7 P3, Q2 a) and feeds an
    /// <c>attack-launched</c> interest event when a wave leaves its rally point (Gather/Hold → March/Ride), so the camera is
    /// on the column before the battle starts. Each wave is told once. Off (<see cref="Enabled"/>) = only what is seen.
    /// No allocation after construction.
    /// </summary>
    public sealed class IntentWatcher
    {
        /// <summary>Squads read per tribe (the AI keeps at most 16).</summary>
        public const int MaxSquads = 16;

        /// <summary>Real ms between two readings.</summary>
        public const int SampleMs = 1000;

        /// <summary>People at which a wave scores the kind's weight (more scores more, up to <see cref="MaxUnits"/>).</summary>
        public const int UnitsAtWeight = 10;

        /// <summary>People counted at most in the score.</summary>
        public const int MaxUnits = 40;

        private readonly SpectatorFeed _feed;
        private readonly int _kind;
        private readonly int _weight;
        private readonly IntentSquad[] _squads = new IntentSquad[MaxSquads];
        private readonly uint[] _told = new uint[(TribeId.MaxTribes + 1) * MaxSquads]; // per tribe: told ids of live waves
        private readonly int[] _toldCount = new int[TribeId.MaxTribes + 1];
        private readonly uint[] _keep = new uint[MaxSquads];
        private long _sampledAt = long.MinValue / 2;

        /// <summary>A watcher feeding <paramref name="feed"/>.</summary>
        public IntentWatcher(SpectatorFeed feed)
        {
            _feed = feed ?? throw new ArgumentNullException(nameof(feed));
            _kind = feed.Hotspots.Catalog.IndexOf(InterestKinds.AttackLaunched);
            _weight = _kind >= 0 ? feed.Hotspots.Catalog.Kinds[_kind].Weight : 0;
        }

        /// <summary>The AI's plans, or null (nothing read).</summary>
        public IAiIntentView View { get; set; }

        /// <summary>Use the AI's intent to get there first (Q2: on by default; console <c>spectator.intent</c>).</summary>
        public bool Enabled { get; set; } = true;

        /// <summary>Waves told so far.</summary>
        public int Told { get; private set; }

        /// <summary>Reads the squads when a second went by on the director's clock; returns true when it read.</summary>
        public bool Update()
        {
            long now = _feed.Hotspots.NowMs;
            if (!Enabled || View == null || _kind < 0 || _weight <= 0 || now - _sampledAt < SampleMs)
            {
                return false;
            }

            _sampledAt = now;
            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                TribeId tribe = TribeId.FromRaw(raw);
                int n = View.CopySquads(tribe, _squads);
                int kept = 0;
                for (int i = 0; i < n; i++)
                {
                    ref readonly IntentSquad squad = ref _squads[i];
                    bool told = WasTold(raw, squad.Id);
                    if (!told && squad.IsAttack && squad.Units > 0 && (squad.Phase == IntentPhase.March || squad.Phase == IntentPhase.Ride))
                    {
                        Tell(tribe, in squad);
                        told = true;
                    }

                    if (told && kept < _keep.Length)
                    {
                        _keep[kept++] = squad.Id;
                    }
                }

                // Only waves still alive are remembered: never more than the squads the AI keeps, so none is told twice.
                Array.Copy(_keep, 0, _told, raw * MaxSquads, kept);
                _toldCount[raw] = kept;
            }

            return true;
        }

        /// <summary>Points of a wave of <paramref name="units"/> people for a kind of <paramref name="weight"/>.</summary>
        public static int Score(int weight, int units) => (int)((long)weight * (UnitsAtWeight + Math.Min(units, MaxUnits)) / (2 * UnitsAtWeight));

        private bool WasTold(int raw, uint id)
        {
            int start = raw * MaxSquads;
            for (int i = 0; i < _toldCount[raw]; i++)
            {
                if (_told[start + i] == id)
                {
                    return true;
                }
            }

            return false;
        }

        private void Tell(TribeId tribe, in IntentSquad squad)
        {
            Told++;
            var e = new InterestEvent(_kind, squad.Centre, Score(_weight, squad.Units), tribe, squad.Enemy, EntityId.None);
            _feed.Add(in e);
        }
    }
}
