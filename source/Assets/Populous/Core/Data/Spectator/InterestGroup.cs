using System;

namespace Populous.Data.Spectator
{
    /// <summary>
    /// A group of interest kinds (battle, magic, ending…, plan F19.7 §3.2): events cluster into hotspots only with their own
    /// group, and a hotspot's score halves every <see cref="HalfLifeMs"/>.
    /// </summary>
    public sealed class InterestGroup
    {
        /// <summary>Group <paramref name="id"/> whose scores halve every <paramref name="halfLifeMs"/> (at least 1: every hotspot fades).</summary>
        public InterestGroup(string id, int halfLifeMs)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            if (halfLifeMs < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(halfLifeMs));
            }

            HalfLifeMs = halfLifeMs;
        }

        /// <summary>Group id.</summary>
        public string Id { get; }

        /// <summary>Real milliseconds for the score to halve (never 0, so a hotspot cannot hold the camera for ever).</summary>
        public int HalfLifeMs { get; }
    }
}
