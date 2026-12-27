using System;
using System.Collections.Generic;
using Populous.App.Matches;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Simulation;

namespace Populous.App.Saving
{
    /// <summary>
    /// Population of every tribe over the match (plan F17.3 L7): one sample every <see cref="EveryTicks"/> ticks, kept in
    /// full and saved as the part <c>stats</c>; the save's header holds a copy cut down to
    /// <see cref="Populous.Data.Saving.SaveHeader.MaxSamples"/> points. App-side only: it reads the world, never changes it.
    /// </summary>
    public sealed class MatchStatsRecorder : IMatchSavePart
    {
        /// <summary>Part id in the save.</summary>
        public const string Id = "stats";

        private const ushort Version = 1;
        private const int MaxStoredSamples = 1 << 20;

        private readonly List<int>[] _samples = new List<int>[TribeId.MaxTribes];
        private long _nextTick;

        /// <summary>A recorder sampling every <paramref name="everySeconds"/> seconds at <paramref name="ticksPerSecond"/>.</summary>
        public MatchStatsRecorder(int ticksPerSecond, int everySeconds = 10)
        {
            if (ticksPerSecond < 1 || everySeconds < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(everySeconds), "at least 1 tick per second and 1 second between samples");
            }

            EveryTicks = ticksPerSecond * everySeconds;
            for (int i = 0; i < _samples.Length; i++)
            {
                _samples[i] = new List<int>();
            }
        }

        /// <inheritdoc/>
        public string PartId => Id;

        /// <summary>Ticks between samples.</summary>
        public int EveryTicks { get; }

        /// <summary>Samples taken.</summary>
        public int Count => _samples[0].Count;

        /// <summary>Takes the samples due by the world's tick (call once per frame; one sample per call at most).</summary>
        public void Observe(World world)
        {
            if (world == null || world.Tick < _nextTick)
            {
                return;
            }

            for (int i = 0; i < TribeId.MaxTribes; i++)
            {
                ref Populous.Simulation.Tribes.TribeEconomyState tribe = ref world.Tribes[TribeId.FromIndex(i)];
                _samples[i].Add(tribe.InPlay ? tribe.People : 0);
            }

            _nextTick = ((world.Tick / EveryTicks) + 1) * EveryTicks;
        }

        /// <summary>The samples of <paramref name="tribe"/>, oldest first.</summary>
        public IReadOnlyList<int> SamplesOf(TribeId tribe) => _samples[tribe.Index];

        /// <summary>
        /// The samples of <paramref name="tribe"/> cut down to at most <paramref name="max"/> points (each the value at the
        /// end of its stretch, the last sample always kept).
        /// </summary>
        public int[] Downsampled(TribeId tribe, int max)
        {
            List<int> all = _samples[tribe.Index];
            if (all.Count <= max)
            {
                return all.ToArray();
            }

            var cut = new int[max];
            for (int i = 0; i < max; i++)
            {
                long end = ((long)(i + 1) * all.Count / max) - 1;
                cut[i] = all[(int)end];
            }

            return cut;
        }

        /// <inheritdoc/>
        public byte[] Save()
        {
            var writer = new StateWriter(64 + (Count * TribeId.MaxTribes * 4));
            writer.BeginBlock(Id, Version);
            writer.Add(EveryTicks);
            writer.Add(_nextTick);
            writer.Add(Count);
            for (int i = 0; i < TribeId.MaxTribes; i++)
            {
                List<int> samples = _samples[i];
                for (int s = 0; s < samples.Count; s++)
                {
                    writer.Add(samples[s]);
                }
            }

            writer.EndBlock();
            return writer.ToArray();
        }

        /// <inheritdoc/>
        public void Load(ReadOnlySpan<byte> data)
        {
            var reader = new StateReader(data.ToArray());
            reader.EnterBlock(Id, Version);
            int every = reader.ReadInt();
            long next = reader.ReadLong();
            int count = reader.ReadCount(MaxStoredSamples);
            if (every != EveryTicks)
            {
                throw new StateFormatException("stats sampled every " + every + " ticks, this recorder every " + EveryTicks);
            }

            if (next < 0)
            {
                throw new StateFormatException("stats: next sample tick " + next);
            }

            var read = new List<int>[TribeId.MaxTribes];
            for (int i = 0; i < read.Length; i++)
            {
                read[i] = new List<int>(count);
                for (int s = 0; s < count; s++)
                {
                    int people = reader.ReadInt();
                    if (people < 0)
                    {
                        throw new StateFormatException("stats: negative population");
                    }

                    read[i].Add(people);
                }
            }

            reader.LeaveBlock();
            for (int i = 0; i < read.Length; i++)
            {
                _samples[i] = read[i];
            }

            _nextTick = next;
        }
    }
}
