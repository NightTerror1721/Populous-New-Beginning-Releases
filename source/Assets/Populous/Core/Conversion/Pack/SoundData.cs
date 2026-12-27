using System;

namespace Populous.Conversion.Pack
{
    /// <summary>A sound as 16-bit samples, interleaved when it has more than one channel.</summary>
    public sealed class SoundData
    {
        /// <summary>A sound.</summary>
        /// <exception cref="ArgumentException">The samples do not fill their channels, or the numbers are not positive.</exception>
        public SoundData(int channels, int frequency, short[] samples)
        {
            Samples = samples ?? throw new ArgumentNullException(nameof(samples));
            if (channels <= 0 || frequency <= 0 || samples.Length % channels != 0)
            {
                throw new ArgumentException(samples.Length + " samples do not make a sound of " + channels + " channels at " + frequency + " Hz");
            }

            Channels = channels;
            Frequency = frequency;
        }

        /// <summary>1 or 2.</summary>
        public int Channels { get; }

        /// <summary>Samples a second of each channel.</summary>
        public int Frequency { get; }

        /// <summary>The samples.</summary>
        public short[] Samples { get; }
    }
}
