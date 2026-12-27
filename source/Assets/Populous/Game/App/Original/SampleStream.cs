using System;
using System.Threading;

namespace Populous.App.Original
{
    /// <summary>Gives 16-bit samples as Unity's audio wants them, a piece at a time: a long clip needs no second copy.</summary>
    internal sealed class SampleStream
    {
        private readonly short[] _samples;
        private readonly int _channels;
        private int _at;

        /// <summary>From the start of <paramref name="samples"/>, interleaved in <paramref name="channels"/>.</summary>
        public SampleStream(short[] samples, int channels)
        {
            _samples = samples;
            _channels = channels;
        }

        /// <summary>Fills <paramref name="data"/> with the next samples; silence after the last. Unity calls it from its audio thread.</summary>
        public void Read(float[] data)
        {
            int from = Volatile.Read(ref _at);
            int count = Math.Min(data.Length, _samples.Length - from);
            for (int i = 0; i < count; i++)
            {
                data[i] = _samples[from + i] / 32768f;
            }

            Array.Clear(data, count, data.Length - count);
            Interlocked.CompareExchange(ref _at, from + count, from); // a move made meanwhile, from another thread, stays
        }

        /// <summary>Goes on from <paramref name="position"/>, counted in samples of each channel.</summary>
        public void MoveTo(int position) => Volatile.Write(ref _at, Math.Min(Math.Max(0, position) * _channels, _samples.Length));
    }
}
