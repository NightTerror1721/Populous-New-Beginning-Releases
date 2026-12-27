using System;
using Populous.Formats.Binary;

namespace Populous.Formats.Video
{
    /// <summary>
    /// Decodes the pictures of a <c>.TGQ</c> video, written like the still pictures of MPEG-1 (ISO 11172-2): squares of 16
    /// pixels, each of four blocks of brightness and two of colour, as sums of cosine waves. One decoder serves one thread; it
    /// keeps its buffers from picture to picture.
    /// </summary>
    public sealed class TgqFrameDecoder
    {
        /// <summary>Bytes of a pixel of <see cref="Decode"/>'s pictures: red, green, blue and 255.</summary>
        public const int PixelBytes = 4;

        private const int HeaderBytes = 8;
        private const int Side = 8;
        private const int Square = 2 * Side;
        private const int BlockSize = Side * Side;

        // Fixed point: waves in 1/16, cosines in 1/8192.
        private const int WaveBits = 4;
        private const int CosineBits = 13;
        private const int LoudestWave = short.MaxValue;

        // The steps of MPEG-1's still pictures (ISO 11172-2, 2.4.3.2), row by row.
        private static readonly byte[] Steps =
        {
            8, 16, 19, 22, 26, 27, 29, 34,
            16, 16, 22, 24, 27, 29, 34, 37,
            19, 22, 26, 27, 29, 34, 34, 38,
            22, 22, 26, 27, 29, 34, 37, 40,
            22, 26, 27, 29, 32, 35, 40, 48,
            26, 27, 29, 32, 35, 40, 48, 58,
            26, 27, 29, 34, 38, 46, 56, 69,
            27, 29, 35, 38, 46, 56, 69, 83,
        };

        private static readonly byte[] ZigZag = MakeZigZag();

        // Half the cosine of 1 … 8 sixteenths of half a turn; the first is the height of the flat wave instead, 1 / sqrt(8).
        private static readonly int[] HalfCosines = { 2896, 4017, 3784, 3406, 2896, 2276, 1567, 799, 0 };
        private static readonly int[] Cosines = MakeCosines();

        private readonly int _width;
        private readonly int _height;
        private readonly int _stride;
        private readonly byte[] _luma;
        private readonly byte[] _blue;
        private readonly byte[] _red;
        private readonly int[] _block = new int[BlockSize];
        private readonly int[] _half = new int[BlockSize];
        private readonly int[] _scales = new int[BlockSize];

        /// <summary>A decoder of pictures of this size.</summary>
        public TgqFrameDecoder(int width, int height)
        {
            _width = width;
            _height = height;
            int across = (width + Square - 1) / Square;
            int down = (height + Square - 1) / Square;
            _stride = across * Square;
            _luma = new byte[_stride * down * Square];
            _blue = new byte[_luma.Length / 4];
            _red = new byte[_luma.Length / 4];
        }

        /// <summary>
        /// Decodes <paramref name="picture"/> into <paramref name="rgba"/>, from the bottom row up as textures want it.
        /// </summary>
        /// <exception cref="OriginalFormatException">The picture is damaged or of another size.</exception>
        public void Decode(ReadOnlySpan<byte> picture, byte[] rgba, string sourceName)
        {
            if (rgba == null || rgba.Length != _width * _height * PixelBytes)
            {
                throw new ArgumentException("needs " + (_width * _height * PixelBytes) + " bytes", nameof(rgba));
            }

            var header = new LittleEndianReader(picture, sourceName);
            int width = header.ReadUInt16();
            int height = header.ReadUInt16();
            if (width != _width || height != _height)
            {
                throw header.ErrorAt(0, "picture of " + width + " x " + height);
            }

            SetQuality(header.ReadByte());
            header.Seek(HeaderBytes);
            var bits = new TgqBitReader(picture.Slice(HeaderBytes));
            int lastLuma = 0;
            int lastBlue = 0;
            int lastRed = 0;
            int halfStride = _stride / 2;
            for (int y = 0; y < _height; y += Square)
            {
                for (int x = 0; x < _width; x += Square)
                {
                    int at = (y * _stride) + x;
                    int half = (y / 2 * halfStride) + (x / 2);
                    bool whole = Block(ref bits, MpegBlockCodes.LumaSizes, ref lastLuma, _luma, at, _stride)
                        && Block(ref bits, MpegBlockCodes.LumaSizes, ref lastLuma, _luma, at + Side, _stride)
                        && Block(ref bits, MpegBlockCodes.LumaSizes, ref lastLuma, _luma, at + (Side * _stride), _stride)
                        && Block(ref bits, MpegBlockCodes.LumaSizes, ref lastLuma, _luma, at + (Side * _stride) + Side, _stride)
                        && Block(ref bits, MpegBlockCodes.ChromaSizes, ref lastBlue, _blue, half, halfStride)
                        && Block(ref bits, MpegBlockCodes.ChromaSizes, ref lastRed, _red, half, halfStride);
                    if (!whole || bits.IsPastEnd)
                    {
                        throw header.ErrorAt(HeaderBytes + (bits.Position / 8), "damaged picture");
                    }
                }
            }

            ToRgba(rgba);
        }

        // From the picture's quality (0 … 107): how much one step of each wave is worth, (107.5 - quality) * 0.625 / 8 times
        // MPEG-1's, in 1/128.
        private void SetQuality(int quality)
        {
            int scale = Math.Max(0, 215 - (2 * quality)) * 5;
            for (int i = 1; i < BlockSize; i++)
            {
                _scales[i] = Steps[i] * scale;
            }

            _scales[0] = Steps[0] << 7;
        }

        private bool Block(ref TgqBitReader bits, int[] sizes, ref int last, byte[] plane, int at, int stride)
        {
            int size = sizes[bits.Peek(MpegBlockCodes.SizeBits)];
            if (size == 0)
            {
                return false;
            }

            bits.Skip(size & 255);
            size >>= 8;
            if (size > 0)
            {
                int change = bits.Read(size);
                if (change < 1 << (size - 1))
                {
                    change -= (1 << size) - 1;
                }

                last += change;
            }

            Array.Clear(_block, 0, BlockSize);
            _block[0] = Wave(last, _scales[0]);
            int place = 0;
            while (true)
            {
                int code = MpegBlockCodes.Coefficients[bits.Peek(MpegBlockCodes.CoefficientBits)];
                if (code == 0)
                {
                    return false;
                }

                bits.Skip(code & 255);
                int run = (code >> 8) & 255;
                int level = code >> 16;
                if (run == MpegBlockCodes.EndOfBlock)
                {
                    break;
                }

                if (run == MpegBlockCodes.Escape)
                {
                    run = bits.Read(6);
                    level = ReadLevel(ref bits);
                }
                else if (bits.Read(1) != 0)
                {
                    level = -level;
                }

                place += run + 1;
                if (place >= BlockSize)
                {
                    return false;
                }

                int wave = ZigZag[place];
                _block[wave] = Wave(level, _scales[wave]);
            }

            if (place == 0)
            {
                Fill(plane, at, stride);
            }
            else
            {
                Transform(plane, at, stride);
            }

            return true;
        }

        private static int Wave(int level, int scale)
        {
            int wave = ((level * scale) + (1 << (6 - WaveBits))) >> (7 - WaveBits);
            return Math.Max(-LoudestWave, Math.Min(LoudestWave, wave));
        }

        // 8 bits, or 8 more when they do not reach.
        private static int ReadLevel(ref TgqBitReader bits)
        {
            int level = (sbyte)bits.Read(8);
            if (level == 0)
            {
                return bits.Read(8);
            }

            if (level == sbyte.MinValue)
            {
                return bits.Read(8) - 256;
            }

            return level;
        }

        private void Fill(byte[] plane, int at, int stride)
        {
            byte value = Clamp((_block[0] + (Side << (WaveBits - 1))) >> (WaveBits + 3));
            for (int y = 0; y < Side; y++)
            {
                new Span<byte>(plane, at + (y * stride), Side).Fill(value);
            }
        }

        // The waves of each row, then of each column.
        private void Transform(byte[] plane, int at, int stride)
        {
            for (int row = 0; row < BlockSize; row += Side)
            {
                if (IsEmpty(row))
                {
                    Array.Clear(_half, row, Side);
                    continue;
                }

                for (int x = 0; x < Side; x++)
                {
                    int sum = 1 << (CosineBits - 1);
                    for (int u = 0; u < Side; u++)
                    {
                        sum += _block[row + u] * Cosines[(x * Side) + u];
                    }

                    _half[row + x] = sum >> CosineBits;
                }
            }

            for (int y = 0; y < Side; y++)
            {
                for (int x = 0; x < Side; x++)
                {
                    int sum = 1 << (CosineBits + WaveBits - 1);
                    for (int v = 0; v < Side; v++)
                    {
                        sum += _half[(v * Side) + x] * Cosines[(y * Side) + v];
                    }

                    plane[at + (y * stride) + x] = Clamp(sum >> (CosineBits + WaveBits));
                }
            }
        }

        // Most of the low rows are.
        private bool IsEmpty(int row)
        {
            for (int u = 0; u < Side; u++)
            {
                if (_block[row + u] != 0)
                {
                    return false;
                }
            }

            return true;
        }

        // ITU-R BT.601, brightness 16 … 235.
        private void ToRgba(byte[] rgba)
        {
            for (int y = 0; y < _height; y++)
            {
                int to = (_height - 1 - y) * _width * PixelBytes;
                int luma = y * _stride;
                int chroma = y / 2 * (_stride / 2);
                for (int x = 0; x < _width; x++)
                {
                    int bright = (298 * (_luma[luma + x] - 16)) + 128;
                    int blue = _blue[chroma + (x / 2)] - 128;
                    int red = _red[chroma + (x / 2)] - 128;
                    rgba[to] = Clamp((bright + (409 * red)) >> 8);
                    rgba[to + 1] = Clamp((bright - (100 * blue) - (208 * red)) >> 8);
                    rgba[to + 2] = Clamp((bright + (516 * blue)) >> 8);
                    rgba[to + 3] = 255;
                    to += PixelBytes;
                }
            }
        }

        private static byte Clamp(int value) => (byte)Math.Max(0, Math.Min(255, value));

        private static byte[] MakeZigZag()
        {
            var order = new byte[BlockSize];
            int place = 0;
            for (int diagonal = 0; diagonal < (2 * Side) - 1; diagonal++)
            {
                for (int i = 0; i <= diagonal; i++)
                {
                    int row = i;
                    if (diagonal % 2 == 0)
                    {
                        row = diagonal - i;
                    }

                    int column = diagonal - row;
                    if (row < Side && column < Side)
                    {
                        order[place++] = (byte)((row * Side) + column);
                    }
                }
            }

            return order;
        }

        private static int[] MakeCosines()
        {
            const int HalfTurn = 2 * Side;
            var cosines = new int[BlockSize];
            for (int x = 0; x < Side; x++)
            {
                for (int u = 0; u < Side; u++)
                {
                    int angle = ((2 * x) + 1) * u % (2 * HalfTurn);
                    angle = Math.Min(angle, (2 * HalfTurn) - angle);
                    int cosine = HalfCosines[Math.Min(angle, HalfTurn - angle)];
                    if (angle > Side)
                    {
                        cosine = -cosine;
                    }

                    cosines[(x * Side) + u] = cosine;
                }
            }

            return cosines;
        }
    }
}
