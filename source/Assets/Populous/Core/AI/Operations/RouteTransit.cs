using System;
using Populous.AI.Knowledge;
using Populous.AI.Parameters;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Simulation;

namespace Populous.AI.Operations
{
    /// <summary>
    /// The third tribes a route is priced against (design module <c>military</c>, part RoutePlanner, transit): per tribe its
    /// known base centre and its transit factor, refilled by <see cref="Refresh"/> for one plan. Owned by the tribe's AI, so
    /// planning allocates nothing.
    /// </summary>
    internal sealed class RouteTransit
    {
        private readonly WorldCoord[] _centres = new WorldCoord[TribeId.MaxTribes];
        private readonly int[] _percent = new int[TribeId.MaxTribes];
        private int _mask;
        private int _avoid;
        private long _tick = long.MinValue;
        private int _skip;


        /// <summary>
        /// Fills the third tribes for a route of the AI in <paramref name="context"/> against <paramref name="target"/>: standing,
        /// not the AI's own, not the target, not allied, with a known base; none below <c>routePlanning</c>
        /// <see cref="RoutePlanner.TransitPlanning"/> or with <c>transitAvoid</c> 0. The tribes are read once a tick; only the
        /// target changes between the plans of one tick.
        /// </summary>
        public void Refresh(in AiContext context, TribeId target)
        {
            AiMilitaryParameters ids = context.Ai.MilitaryParameters;
            _avoid = context.Parameters.Get(ids.TransitAvoid);
            _skip = target.IsNeutral ? 0 : 1 << target.Index;
            if (_avoid <= 0 || context.Parameters.Get(ids.RoutePlanning) < RoutePlanner.TransitPlanning)
            {
                _skip = -1; // off: every tribe skipped
                return;
            }

            if (_tick == context.Tick)
            {
                return;
            }

            _tick = context.Tick;
            _mask = 0;
            IWorldView view = context.View;
            MapMetrics metrics = view.Map.Metrics;
            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                TribeId tribe = TribeId.FromRaw(raw);
                if (tribe == context.Tribe || !view.Tribes.IsStanding(tribe) || view.Relations.IsAllied(tribe, context.Tribe))
                {
                    continue;
                }

                EnemyEstimate estimate = context.Ai.Knowledge.Estimate(tribe, context.Tick, metrics);
                if (!estimate.HasBase)
                {
                    continue;
                }

                int index = tribe.Index;
                _centres[index] = estimate.BaseCentre;
                _percent[index] = Math.Min(RoutePlanner.TransitMaxPercent, 100 + (estimate.Military * RoutePlanner.TransitPerSoldier));
                _mask |= 1 << index;
            }
        }

        /// <summary>
        /// The transit cost in ticks of the leg <paramref name="from"/> → <paramref name="to"/> travelled at
        /// <paramref name="ticksPerCell"/>: for each third tribe, the leg's ticks within its reach × its factor × transitAvoid / 50;
        /// the tribes reached are added to <paramref name="crosses"/>.
        /// </summary>
        public long Leg(in AiContext context, WorldCoord from, WorldCoord to, int ticksPerCell, ref int crosses)
        {
            int mask = _mask & ~_skip;
            if (mask == 0)
            {
                return 0;
            }

            MapMetrics metrics = context.View.Map.Metrics;
            WorldOffset offset = metrics.Offset(from, to);
            int cells = metrics.DistanceUnits(from, to) / MapMetrics.UnitsPerCell;
            int steps = Math.Max(1, cells / RoutePlanner.TransitStepCells);
            int reach = RoutePlanner.TransitReachCells * MapMetrics.UnitsPerCell;
            long total = 0;
            for (int index = 0; index < TribeId.MaxTribes; index++)
            {
                if ((mask & (1 << index)) == 0)
                {
                    continue;
                }

                int inside = 0;
                for (int step = 0; step <= steps; step++)
                {
                    long x = (long)offset.RawX * step / steps;
                    long z = (long)offset.RawZ * step / steps;
                    WorldCoord at = metrics.Wrap(from + WorldOffset.FromRaw((int)x, (int)z));
                    if (metrics.DistanceUnits(at, _centres[index]) <= reach)
                    {
                        inside++;
                    }
                }

                if (inside == 0)
                {
                    continue;
                }

                crosses |= 1 << index;
                long ticks = (long)inside * cells * ticksPerCell / (steps + 1);
                total += ticks * _percent[index] / 100 * _avoid / 50;
            }

            return total;
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.Add(_centres.Length);
            for (int i = 0; i < _centres.Length; i++)
            {
                writer.Add(_centres[i]);
            }

            writer.AddArray(_percent);
            writer.Add(_mask);
            writer.Add(_avoid);
            writer.Add(_tick);
            writer.Add(_skip);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            reader.ExpectCount(_centres.Length);
            for (int i = 0; i < _centres.Length; i++)
            {
                _centres[i] = reader.ReadWorldCoord();
            }

            reader.ReadArray(_percent.AsSpan());
            _mask = reader.ReadInt();
            _avoid = reader.ReadInt();
            _tick = reader.ReadLong();
            _skip = reader.ReadInt();
        }
    }
}
