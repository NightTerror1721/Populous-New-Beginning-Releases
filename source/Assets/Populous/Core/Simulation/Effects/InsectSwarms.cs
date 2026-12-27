using System;
using System.Collections.Generic;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Simulation.Hazards;

namespace Populous.Simulation.Effects
{
    /// <summary>
    /// The insect plague's flies (model 27): simulated, because the plague waits for them to be inside a building before its
    /// people run out. One <see cref="InsectSwarm"/> per plague effect, made by <c>spawn-swarm</c>, moved by <c>move-swarm</c>
    /// and <c>visit-building</c>, released with the effect. A carrier (a whirlwind's <c>lift-flies</c>) may take flies round
    /// its spiral (<see cref="ICarriedSet.AdvanceCarried"/>). The view reads them through <see cref="ISwarmsView"/>. Hashed.
    /// </summary>
    public sealed class InsectSwarms : ISwarmsView, ICarriedSet, IStateHashable
    {
        /// <summary>Dots of a fly: the fly and five more.</summary>
        public const int DotsPerFly = 6;

        private readonly List<InsectSwarm> _swarms = new List<InsectSwarm>();

        // Swarms of released effects, kept for the next swarm of the same size (0 B per cast). Not match state: a pooled swarm is
        // reset before use (InsectSwarm.Reset), so a restored match without it plays the same.
        private readonly List<InsectSwarm> _free = new List<InsectSwarm>();

        /// <inheritdoc />
        public int Count => _swarms.Count;

        /// <summary>Swarm <paramref name="index"/> (0 … <see cref="Count"/> − 1).</summary>
        internal InsectSwarm this[int index] => _swarms[index];

        /// <inheritdoc />
        public InsectSwarm Of(EntityId effect)
        {
            for (int i = 0; i < _swarms.Count; i++)
            {
                if (_swarms[i].Effect == effect)
                {
                    return _swarms[i];
                }
            }

            return null;
        }

        /// <summary>The swarm of <paramref name="effect"/>, made with <paramref name="flies"/> flies when it has none.</summary>
        internal InsectSwarm Ensure(EntityId effect, int flies)
        {
            InsectSwarm swarm = Of(effect);
            if (swarm == null)
            {
                swarm = TakeFree(effect, flies) ?? new InsectSwarm(effect, flies);
                _swarms.Add(swarm);
            }

            return swarm;
        }

        /// <summary>
        /// Every fly in <paramref name="cell"/> not carried and not gone goes round <paramref name="carrier"/>'s spiral from
        /// point rand(<paramref name="spread"/>) + 1 (in the original: state (rand &amp; 3) + 4), drawing from
        /// <paramref name="rng"/>. Returns the flies caught.
        /// </summary>
        internal int Catch(MapMetrics metrics, CellCoord cell, EntityId carrier, int spread, in SpiralLift lift, ref uint rng)
        {
            int caught = 0;
            for (int s = 0; s < _swarms.Count; s++)
            {
                InsectSwarm swarm = _swarms[s];
                for (int f = 0; f < swarm.Count; f++)
                {
                    if (!swarm.Carrier[f].IsNone || swarm.State[f] == InsectSwarm.Gone || metrics.CellOf(WorldCoord.FromUnits(swarm.X[f], swarm.Z[f])) != cell)
                    {
                        continue;
                    }

                    swarm.CarryStep[f] = SpiralLift.Next(ref rng, spread) + 1;
                    swarm.Carrier[f] = carrier;
                    swarm.CarryLift[f] = lift;
                    caught++;
                }
            }

            return caught;
        }

        /// <summary>
        /// One turn of the carried flies (run by <see cref="WhirlwindCarries"/>): a fly on point n of its carrier's spiral
        /// (drawing from the carrier's own stream), then n + 1; past the spiral's last point, gone, or with its carrier gone,
        /// it hovers again.
        /// </summary>
        void ICarriedSet.AdvanceCarried(World world)
        {
            MapMetrics metrics = world.Map.Metrics;
            for (int s = 0; s < _swarms.Count; s++)
            {
                InsectSwarm swarm = _swarms[s];
                for (int f = 0; f < swarm.Count; f++)
                {
                    EntityId carrier = swarm.Carrier[f];
                    if (carrier.IsNone)
                    {
                        continue;
                    }

                    if (swarm.State[f] == InsectSwarm.Gone || swarm.CarryStep[f] > swarm.CarryLift[f].Turns || !WhirlwindCarries.Carries(world, carrier))
                    {
                        if (swarm.State[f] != InsectSwarm.Gone)
                        {
                            swarm.State[f] = 0;
                        }

                        swarm.Carrier[f] = EntityId.None;
                        continue;
                    }

                    ref Entities.EffectData data = ref world.Entities.Effects.Get(carrier);
                    WorldCoord at = WorldCoord.FromUnits(swarm.X[f], swarm.Z[f]);
                    int altitude = swarm.Y[f];
                    swarm.CarryLift[f].Point(metrics, data.Transform.Position, data.Transform.Altitude, swarm.CarryStep[f], ref data.Rng, ref at, ref altitude);
                    swarm.X[f] = at.UnitsX;
                    swarm.Z[f] = at.UnitsZ;
                    swarm.Y[f] = altitude;
                    swarm.CarryStep[f]++;
                }
            }
        }

        /// <summary>Drops the swarm of <paramref name="effect"/> (the effect is released).</summary>
        internal void Remove(EntityId effect)
        {
            for (int i = _swarms.Count - 1; i >= 0; i--)
            {
                if (_swarms[i].Effect == effect)
                {
                    _free.Add(_swarms[i]);
                    _swarms.RemoveAt(i);
                }
            }
        }

        // A released swarm of exactly flies flies, reset for effect, or null.
        private InsectSwarm TakeFree(EntityId effect, int flies)
        {
            for (int i = _free.Count - 1; i >= 0; i--)
            {
                InsectSwarm swarm = _free[i];
                if (swarm.Count == flies)
                {
                    _free.RemoveAt(i);
                    swarm.Reset(effect);
                    return swarm;
                }
            }

            return null;
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(_swarms.Count);
            foreach (InsectSwarm swarm in _swarms)
            {
                swarm.AppendTo(ref hasher);
            }
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.Add(_swarms.Count);
            for (int i = 0; i < _swarms.Count; i++)
            {
                writer.Add(_swarms[i].Effect);
                writer.Add(_swarms[i].Count);
                _swarms[i].WriteState(writer);
            }
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            _swarms.Clear();
            int swarms = reader.ReadCount(1 << 16);
            for (int i = 0; i < swarms; i++)
            {
                EntityId effect = reader.ReadEntityId();
                var swarm = new InsectSwarm(effect, reader.ReadCount(1 << 16));
                swarm.ReadState(reader);
                _swarms.Add(swarm);
            }
        }
    }
}
