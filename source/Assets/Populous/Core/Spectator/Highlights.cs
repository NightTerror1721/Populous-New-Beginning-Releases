using System;
using Populous.Core.Identity;

namespace Populous.Spectator
{
    /// <summary>
    /// The match's top <see cref="Capacity"/> moments (plan F19.7 P14): every hotspot is watched while it lives and kept by
    /// its peak score (time, kind, tribes, place, and the spell or building of its feed line). For the end summary's list
    /// and the marks on its timeline. No allocation after construction.
    /// </summary>
    public sealed class Highlights
    {
        /// <summary>Moments kept.</summary>
        public const int Capacity = 12;

        private readonly Highlight[] _items = new Highlight[Capacity];

        /// <summary>Moments kept so far.</summary>
        public int Count { get; private set; }

        /// <summary>Changes whenever the list changes.</summary>
        public int Version { get; private set; }

        /// <summary>Moment <paramref name="index"/> (not sorted; see <see cref="CopySorted"/>).</summary>
        public ref readonly Highlight this[int index] => ref _items[index];

        /// <summary>Looks at every live hotspot at game tick <paramref name="tick"/>; <paramref name="log"/> names the tribes and detail.</summary>
        public void Observe(HotspotTracker spots, SpectatorLog log, long tick)
        {
            if (spots == null)
            {
                return;
            }

            for (int i = 0; i < spots.Count; i++)
            {
                ref readonly Hotspot spot = ref spots[i];
                Keep(in spot, log, tick);
            }
        }

        /// <summary>Copies the moments into <paramref name="into"/>, highest peak first (ties: earlier first); returns how many.</summary>
        public int CopySorted(Span<Highlight> into)
        {
            int n = Math.Min(Count, into.Length);
            for (int k = 0; k < n; k++)
            {
                int best = -1;
                for (int i = 0; i < Count; i++)
                {
                    if (Taken(into, k, _items[i].Hotspot))
                    {
                        continue;
                    }

                    if (best < 0 || _items[i].Peak > _items[best].Peak || (_items[i].Peak == _items[best].Peak && _items[i].Tick < _items[best].Tick))
                    {
                        best = i;
                    }
                }

                into[k] = _items[best];
            }

            return n;
        }

        /// <summary>Forgets every moment.</summary>
        public void Clear()
        {
            Count = 0;
            Version++;
        }

        private static bool Taken(Span<Highlight> into, int filled, int hotspot)
        {
            for (int j = 0; j < filled; j++)
            {
                if (into[j].Hotspot == hotspot)
                {
                    return true;
                }
            }

            return false;
        }

        private void Keep(in Hotspot spot, SpectatorLog log, long tick)
        {
            int score = spot.Score;
            int weakest = -1;
            for (int i = 0; i < Count; i++)
            {
                if (_items[i].Hotspot == spot.Id)
                {
                    if (score > _items[i].Peak)
                    {
                        _items[i].Peak = score;
                        _items[i].At = spot.Centre;
                        Version++;
                    }

                    return;
                }

                if (weakest < 0 || _items[i].Peak < _items[weakest].Peak)
                {
                    weakest = i;
                }
            }

            int slot = Count < Capacity ? Count : weakest;
            if (Count == Capacity && score <= _items[weakest].Peak)
            {
                return;
            }

            _items[slot] = New(in spot, log, tick);
            if (Count < Capacity)
            {
                Count++;
            }

            Version++;
        }

        private static Highlight New(in Hotspot spot, SpectatorLog log, long tick)
        {
            var h = new Highlight
            {
                Hotspot = spot.Id,
                Kind = spot.Kind,
                Tribe = spot.Tribe,
                Other = TribeId.Neutral,
                Detail = InterestEvent.NoDetail,
                At = spot.Centre,
                Peak = spot.Score,
                Tick = tick,
            };
            for (int i = 0; log != null && i < log.Count; i++)
            {
                ref readonly SpectatorLogEntry line = ref log[i];
                if (line.Hotspot == spot.Id)
                {
                    h.Kind = line.Kind;
                    h.Tribe = line.Tribe;
                    h.Other = line.Other;
                    h.Detail = line.Detail;
                }
            }

            return h;
        }
    }
}
