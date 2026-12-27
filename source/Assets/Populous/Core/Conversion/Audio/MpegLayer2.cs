using System;
using System.Collections.Generic;
using Populous.Formats.Binary;

namespace Populous.Conversion.Audio
{
    /// <summary>
    /// Decodes MPEG-2 Layer II (ISO 13818-3, low sampling rates) to 16-bit PCM: the drones of <c>PopDrones22.sdt</c> are kept
    /// so.
    /// </summary>
    public static class MpegLayer2
    {
        /// <summary>Samples of each channel in a frame.</summary>
        public const int FrameSamples = 1152;

        private const int Bands = 32;
        private const int CodedBands = 30;
        private const int HeaderBytes = 4;
        private const int JointStereo = 1;
        private const int Mono = 3;

        private static readonly int[] KiloBits = { 0, 8, 16, 24, 32, 40, 48, 56, 64, 80, 96, 112, 128, 144, 160 };
        private static readonly int[] Rates = { 22050, 24000, 16000 };

        // Steps of the quantiser by allocation code: bands 0-3 (4 bits), 4-10 (3 bits) and 11-29 (2 bits).
        private static readonly int[] LowSteps = { 0, 3, 5, 7, 9, 15, 31, 63, 127, 255, 511, 1023, 2047, 4095, 8191, 16383 };
        private static readonly int[] MiddleSteps = { 0, 3, 5, 9, 15, 31, 63, 127 };
        private static readonly int[] HighSteps = { 0, 3, 5, 9 };

        // First half of the synthesis window, in 1/65536; the rest mirrors it.
        private static readonly int[] HalfWindow =
        {
            0, -1, -1, -1, -1, -1, -1, -2, -2, -2, -2, -3, -3, -4, -4, -5,
            -5, -6, -7, -7, -8, -9, -10, -11, -13, -14, -16, -17, -19, -21, -24, -26,
            -29, -31, -35, -38, -41, -45, -49, -53, -58, -63, -68, -73, -79, -85, -91, -97,
            -104, -111, -117, -125, -132, -139, -147, -154, -161, -169, -176, -183, -190, -196, -202, -208,
            213, 218, 222, 225, 227, 228, 228, 227, 224, 221, 215, 208, 200, 189, 177, 163,
            146, 127, 106, 83, 57, 29, -2, -36, -72, -111, -153, -197, -244, -294, -347, -401,
            -459, -519, -581, -645, -711, -779, -848, -919, -991, -1064, -1137, -1210, -1283, -1356, -1428, -1498,
            -1567, -1634, -1698, -1759, -1817, -1870, -1919, -1962, -2001, -2032, -2057, -2075, -2085, -2087, -2080, -2063,
            2037, 2000, 1952, 1893, 1822, 1739, 1644, 1535, 1414, 1280, 1131, 970, 794, 605, 402, 185,
            -45, -288, -545, -814, -1095, -1388, -1692, -2006, -2330, -2663, -3004, -3351, -3705, -4063, -4425, -4788,
            -5153, -5517, -5879, -6237, -6589, -6935, -7271, -7597, -7910, -8209, -8491, -8755, -8998, -9219, -9416, -9585,
            -9727, -9838, -9916, -9959, -9966, -9935, -9863, -9750, -9592, -9389, -9139, -8840, -8492, -8092, -7640, -7134,
            6574, 5959, 5288, 4561, 3776, 2935, 2037, 1082, 70, -998, -2122, -3300, -4533, -5818, -7154, -8540,
            -9975, -11455, -12980, -14548, -16155, -17799, -19478, -21189, -22929, -24694, -26482, -28289, -30112, -31947, -33791, -35640,
            -37489, -39336, -41176, -43006, -44821, -46617, -48390, -50137, -51853, -53534, -55178, -56778, -58333, -59838, -61289, -62684,
            -64019, -65290, -66494, -67629, -68692, -69679, -70590, -71420, -72169, -72835, -73415, -73908, -74313, -74630, -74856, -74992,
            75038,
        };

        private static readonly float[] Window = MakeWindow();
        private static readonly float[] Cosines = MakeCosines();
        private static readonly float[] Scales = MakeScales();

        /// <summary>The samples of <paramref name="data"/>, interleaved. A last frame cut short is dropped.</summary>
        /// <exception cref="OriginalFormatException">It is not a run of such frames.</exception>
        public static short[] Decode(ReadOnlySpan<byte> data, string sourceName, out int channels, out int rate)
        {
            channels = 0;
            rate = 0;
            var pcm = new List<short[]>();
            Synthesis[] synthesis = null;
            int at = 0;
            while (at + HeaderBytes <= data.Length)
            {
                int bitRate = data[at + 2] >> 4;
                int rateCode = (data[at + 2] >> 2) & 3;
                if (data[at] != 0xff || (data[at + 1] & 0xfe) != 0xf4 || bitRate == 0 || bitRate == 15 || rateCode == 3)
                {
                    throw new OriginalFormatException(sourceName, at, "no MPEG-2 Layer II frame");
                }

                int mode = data[at + 3] >> 6;
                int frameChannels = mode == Mono ? 1 : 2;
                if (synthesis == null)
                {
                    channels = frameChannels;
                    rate = Rates[rateCode];
                    synthesis = new Synthesis[channels];
                    for (int c = 0; c < channels; c++)
                    {
                        synthesis[c] = new Synthesis();
                    }
                }
                else if (frameChannels != channels || Rates[rateCode] != rate)
                {
                    throw new OriginalFormatException(sourceName, at, "the frames change of channels or rate");
                }

                int length = (144000 * KiloBits[bitRate] / rate) + ((data[at + 2] >> 1) & 1);
                if (at + length > data.Length)
                {
                    break;
                }

                bool check = (data[at + 1] & 1) == 0;
                int joint = mode == JointStereo ? 4 * (((data[at + 3] >> 4) & 3) + 1) : CodedBands;
                var bits = new Bits(data.Slice(at, length), (HeaderBytes + (check ? 2 : 0)) * 8, sourceName, at);
                pcm.Add(Frame(ref bits, channels, joint, synthesis));
                at += length;
            }

            var samples = new short[pcm.Count * FrameSamples * channels];
            for (int i = 0; i < pcm.Count; i++)
            {
                pcm[i].CopyTo(samples, i * FrameSamples * channels);
            }

            return samples;
        }

        // From band `joint` up the channels share their samples, each with its own scale.
        private static short[] Frame(ref Bits bits, int channels, int joint, Synthesis[] synthesis)
        {
            var steps = new int[CodedBands, 2];
            for (int band = 0; band < CodedBands; band++)
            {
                int[] table = band < 4 ? LowSteps : band < 11 ? MiddleSteps : HighSteps;
                int size = band < 4 ? 4 : band < 11 ? 3 : 2;
                steps[band, 0] = table[bits.Read(size)];
                steps[band, 1] = channels == 1 ? 0 : band < joint ? table[bits.Read(size)] : steps[band, 0];
            }

            float[,,] scales = ReadScales(ref bits, channels, steps);
            var output = new short[FrameSamples * channels];
            var values = new float[2, 3, Bands];
            var three = new float[3];
            for (int granule = 0; granule < 12; granule++)
            {
                Array.Clear(values, 0, values.Length);
                for (int band = 0; band < CodedBands; band++)
                {
                    for (int c = 0; c < channels; c++)
                    {
                        if (steps[band, c] == 0)
                        {
                            continue;
                        }

                        if (c == 0 || band < joint)
                        {
                            ReadThree(ref bits, steps[band, c], three);
                        }

                        for (int i = 0; i < 3; i++)
                        {
                            values[c, i, band] = three[i] * scales[band, c, granule / 4];
                        }
                    }
                }

                for (int c = 0; c < channels; c++)
                {
                    for (int i = 0; i < 3; i++)
                    {
                        synthesis[c].Add(values, c, i, output, (((granule * 3) + i) * Bands * channels) + c, channels);
                    }
                }
            }

            return output;
        }

        private static float[,,] ReadScales(ref Bits bits, int channels, int[,] steps)
        {
            var shared = new int[CodedBands, 2];
            for (int band = 0; band < CodedBands; band++)
            {
                for (int c = 0; c < channels; c++)
                {
                    shared[band, c] = steps[band, c] != 0 ? bits.Read(2) : 0;
                }
            }

            var scales = new float[CodedBands, 2, 3];
            for (int band = 0; band < CodedBands; band++)
            {
                for (int c = 0; c < channels; c++)
                {
                    if (steps[band, c] == 0)
                    {
                        continue;
                    }

                    // 0: three of them; 1: the first for two parts; 2: one for all; 3: the second for two parts.
                    int how = shared[band, c];
                    float first = Scales[bits.Read(6)];
                    float second = how == 0 || how == 3 ? Scales[bits.Read(6)] : first;
                    float third = how == 0 || how == 1 ? Scales[bits.Read(6)] : second;
                    scales[band, c, 0] = first;
                    scales[band, c, 1] = second;
                    scales[band, c, 2] = third;
                }
            }

            return scales;
        }

        private static void ReadThree(ref Bits bits, int steps, float[] three)
        {
            // Three samples of 3, 5 or 9 steps go in one code.
            int code = steps == 3 ? bits.Read(5) : steps == 5 ? bits.Read(7) : steps == 9 ? bits.Read(10) : -1;
            int size = 0;
            while (code < 0 && (1 << size) <= steps)
            {
                size++;
            }

            for (int i = 0; i < 3; i++)
            {
                int value;
                if (code < 0)
                {
                    value = bits.Read(size);
                }
                else
                {
                    value = code % steps;
                    code /= steps;
                }

                three[i] = ((2 * value) - (steps - 1)) / (float)steps;
            }
        }

        private static float[] MakeWindow()
        {
            var window = new float[512];
            for (int i = 0; i < window.Length; i++)
            {
                int value = i <= 256 ? HalfWindow[i] : i % 64 == 0 ? HalfWindow[512 - i] : -HalfWindow[512 - i];
                window[i] = value / 65536f;
            }

            return window;
        }

        // cos(p (2k + 1) pi / 64), k < 16: the other half of the bands mirrors it, negated when p is odd.
        private static float[] MakeCosines()
        {
            var cosines = new float[Bands * 16];
            for (int p = 0; p < Bands; p++)
            {
                for (int k = 0; k < 16; k++)
                {
                    cosines[(p * 16) + k] = (float)Math.Cos(p * ((2 * k) + 1) * Math.PI / 64);
                }
            }

            return cosines;
        }

        private static float[] MakeScales()
        {
            var scales = new float[64];
            for (int i = 0; i < scales.Length; i++)
            {
                scales[i] = (float)Math.Pow(2, 1 - (i / 3.0));
            }

            return scales;
        }

        // Turns 32 bands into 32 samples; it keeps the last 16 results of the matrix, as the window spans them.
        private sealed class Synthesis
        {
            private const int Kept = 16;
            private const int Row = 64;

            private readonly float[] _rows = new float[Kept * Row];
            private readonly float[] _even = new float[16];
            private readonly float[] _odd = new float[16];
            private readonly float[] _sums = new float[Bands];
            private int _last;

            public void Add(float[,,] values, int channel, int part, short[] output, int at, int step)
            {
                for (int k = 0; k < 16; k++)
                {
                    float low = values[channel, part, k], high = values[channel, part, 31 - k];
                    _even[k] = low + high;
                    _odd[k] = low - high;
                }

                for (int p = 0; p < Bands; p++)
                {
                    float[] half = (p & 1) == 0 ? _even : _odd;
                    float sum = 0;
                    for (int k = 0; k < 16; k++)
                    {
                        sum += half[k] * Cosines[(p * 16) + k];
                    }

                    _sums[p] = sum;
                }

                _last = (_last + Kept - 1) % Kept;
                int row = _last * Row;
                for (int i = 0; i < Row; i++)
                {
                    int p = i + 16;
                    _rows[row + i] = p < 32 ? _sums[p] : p == 32 ? 0 : p <= 64 ? -_sums[64 - p] : -_sums[p - 64];
                }

                for (int j = 0; j < Bands; j++)
                {
                    float sum = 0;
                    for (int i = 0; i < Kept; i++)
                    {
                        sum += _rows[(((_last + i) % Kept) * Row) + j + ((i & 1) * Bands)] * Window[j + (i * Bands)];
                    }

                    output[at + (j * step)] = (short)Math.Max(short.MinValue, Math.Min(short.MaxValue, Math.Round(sum * 32768)));
                }
            }
        }

        private ref struct Bits
        {
            private readonly ReadOnlySpan<byte> _data;
            private readonly string _source;
            private readonly int _offset;
            private int _at;

            public Bits(ReadOnlySpan<byte> data, int at, string source, int offset)
            {
                _data = data;
                _at = at;
                _source = source;
                _offset = offset;
            }

            public int Read(int count)
            {
                if (_at + count > _data.Length * 8)
                {
                    throw new OriginalFormatException(_source, _offset, "an MPEG frame longer than its bytes");
                }

                int value = 0;
                for (int i = 0; i < count; i++, _at++)
                {
                    value = (value << 1) | ((_data[_at >> 3] >> (7 - (_at & 7))) & 1);
                }

                return value;
            }
        }
    }
}
