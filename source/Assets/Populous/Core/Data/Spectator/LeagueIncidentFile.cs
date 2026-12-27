using System;
using System.Collections.Generic;

namespace Populous.Data.Spectator
{
    /// <summary>
    /// The incidents of one AI league game (<c>incidents.json</c> written by <c>league.py view</c>, plan F19.7 P16), in tick
    /// order, with the names of their kinds (<c>stuck_unit</c>, <c>vehicle_stuck</c>, …).
    /// </summary>
    public sealed class LeagueIncidentFile
    {
        /// <summary>The incidents of game <paramref name="game"/>; <paramref name="incidents"/> are sorted by tick here, equal ticks in their order.</summary>
        public LeagueIncidentFile(string game, IReadOnlyList<string> kinds, IReadOnlyList<LeagueIncident> incidents)
        {
            Game = game ?? string.Empty;
            Kinds = kinds ?? throw new ArgumentNullException(nameof(kinds));
            if (incidents == null)
            {
                throw new ArgumentNullException(nameof(incidents));
            }

            var sorted = new LeagueIncident[incidents.Count];
            var order = new int[incidents.Count];
            for (int i = 0; i < sorted.Length; i++)
            {
                order[i] = i;
                if ((uint)incidents[i].Kind >= (uint)kinds.Count)
                {
                    throw new ArgumentException("incident " + i + " names kind " + incidents[i].Kind + " of " + kinds.Count, nameof(incidents));
                }
            }

            // Stable: by tick, then in the file's order (Array.Sort alone is not stable).
            Array.Sort(order, (a, b) =>
            {
                int byTick = incidents[a].Tick.CompareTo(incidents[b].Tick);
                return byTick != 0 ? byTick : a.CompareTo(b);
            });
            for (int i = 0; i < order.Length; i++)
            {
                sorted[i] = incidents[order[i]];
            }

            Incidents = sorted;
        }

        /// <summary>The league game's name (informative).</summary>
        public string Game { get; }

        /// <summary>The kinds' names, as detect.py calls them.</summary>
        public IReadOnlyList<string> Kinds { get; }

        /// <summary>The incidents, by tick.</summary>
        public IReadOnlyList<LeagueIncident> Incidents { get; }
    }
}
