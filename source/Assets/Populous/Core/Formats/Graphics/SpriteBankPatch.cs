using System;
using System.Collections.Generic;
using System.IO;
using Populous.Formats.Binary;

namespace Populous.Formats.Graphics
{
    /// <summary>
    /// The sprites of one bank as the difference from another's (plan F18.5.6, D11): for each changed sprite, the colour shift
    /// that explains most of it and only the pixels the shift does not. A sprite that is a copy or a recolouring therefore
    /// carries no pixel at all. Layout (little-endian; "vint" = 7 bits a byte, low first): <c>SBP1</c>, vint sprites; per
    /// sprite vint index − previous, u8 shift (<see cref="NoShift"/> = none), vint width, vint height, then runs of vint
    /// unchanged pixels and vint (count · 2 + erased): count 0 ends the sprite, a run that is not erased carries its pixels.
    /// </summary>
    public static class SpriteBankPatch
    {
        private const string Magic = "SBP1";
        private const byte NoShift = 0xff;

        // The four tribe ramps of a bank and where the 1.5 moved them for tribes 5-8 (measured).
        private static readonly byte[][] Shifts =
        {
            Shift((216, 223, 140)),
            Shift((240, 247, 208)),
            Shift((232, 235, 160), (236, 239, 164)),
            Shift((224, 231, 132)),
        };

        /// <summary>What turns the sprites <paramref name="indices"/> of <paramref name="from"/> into those of <paramref name="to"/>.</summary>
        /// <exception cref="ArgumentException">A sprite is not in both banks with the same size.</exception>
        public static byte[] Create(OriginalSpriteBank from, OriginalSpriteBank to, IEnumerable<int> indices)
        {
            var records = new MemoryStream();
            int count = 0, previous = 0;
            foreach (int index in new SortedSet<int>(indices))
            {
                OriginalSprite a = from[index], b = to[index];
                if (a.Width != b.Width || a.Height != b.Height)
                {
                    throw new ArgumentException("sprite " + index + " has another size", nameof(to));
                }

                int best = -1, differences = Differences(a, b, null);
                if (differences == 0)
                {
                    continue;
                }

                for (int s = 0; s < Shifts.Length; s++)
                {
                    int left = Differences(a, b, Shifts[s]);
                    if (left < differences)
                    {
                        differences = left;
                        best = s;
                    }
                }

                WriteInt(records, index - previous);
                previous = index;
                records.WriteByte(best < 0 ? NoShift : (byte)best);
                WriteInt(records, a.Width);
                WriteInt(records, a.Height);
                WriteRuns(records, a, b, best < 0 ? null : Shifts[best]);
                count++;
            }

            var patch = new MemoryStream();
            foreach (char c in Magic)
            {
                patch.WriteByte((byte)c);
            }

            WriteInt(patch, count);
            records.WriteTo(patch);
            return patch.ToArray();
        }

        /// <summary>A copy of <paramref name="from"/> with the sprites of <paramref name="patch"/> changed.</summary>
        /// <exception cref="OriginalFormatException">Not a patch, a damaged one, or one of another bank.</exception>
        public static OriginalSpriteBank Apply(OriginalSpriteBank from, byte[] patch, string sourceName)
        {
            if (from == null)
            {
                throw new ArgumentNullException(nameof(from));
            }

            if (patch == null)
            {
                throw new ArgumentNullException(nameof(patch));
            }

            var sprites = new OriginalSprite[from.Count];
            for (int i = 0; i < sprites.Length; i++)
            {
                sprites[i] = from[i];
            }

            int at = 0;
            foreach (char c in Magic)
            {
                if (Next(patch, ref at, sourceName) != c)
                {
                    throw new OriginalFormatException(sourceName, 0, "not a " + Magic + " sprite patch");
                }
            }

            int count = ReadInt(patch, ref at, sourceName);
            int index = 0;
            for (int i = 0; i < count; i++)
            {
                int record = at;
                index += ReadInt(patch, ref at, sourceName);
                byte shift = Next(patch, ref at, sourceName);
                int width = ReadInt(patch, ref at, sourceName);
                int height = ReadInt(patch, ref at, sourceName);
                if (!from.Contains(index) || from[index].Width != width || from[index].Height != height)
                {
                    throw new OriginalFormatException(sourceName, record, "sprite " + index + " of " + from.SourceName + " is not the one it changes");
                }

                if (shift != NoShift && shift >= Shifts.Length)
                {
                    throw new OriginalFormatException(sourceName, record, "unknown colour shift " + shift);
                }

                sprites[index] = Changed(from[index], shift == NoShift ? null : Shifts[shift], patch, ref at, sourceName);
            }

            return new OriginalSpriteBank(sourceName, sprites);
        }

        private static OriginalSprite Changed(OriginalSprite sprite, byte[] shift, byte[] patch, ref int at, string sourceName)
        {
            byte[] pixels = shift == null ? sprite.Pixels.ToArray() : sprite.Recoloured(shift).Pixels.ToArray();
            byte[] opaque = sprite.Opaque.ToArray();
            int p = 0;
            while (true)
            {
                int start = at;
                int skip = ReadInt(patch, ref at, sourceName);
                int run = ReadInt(patch, ref at, sourceName);
                int length = run >> 1;
                if (length == 0)
                {
                    return new OriginalSprite(sprite.Width, sprite.Height, pixels, opaque);
                }

                if (skip > pixels.Length - p || length > pixels.Length - p - skip)
                {
                    throw new OriginalFormatException(sourceName, start, "a run goes past its sprite");
                }

                p += skip;
                bool erased = (run & 1) != 0;
                for (int i = 0; i < length; i++, p++)
                {
                    pixels[p] = erased ? (byte)0 : Next(patch, ref at, sourceName);
                    opaque[p] = erased ? (byte)0 : (byte)1;
                }
            }
        }

        private static void WriteRuns(Stream output, OriginalSprite a, OriginalSprite b, byte[] shift)
        {
            int length = a.Pixels.Length;
            int p = 0;
            while (true)
            {
                int start = p;
                while (p < length && Same(a, b, shift, p))
                {
                    p++;
                }

                if (p == length)
                {
                    WriteInt(output, 0);
                    WriteInt(output, 0);
                    return;
                }

                WriteInt(output, p - start);
                bool erased = b.Opaque[p] == 0;
                int erasedBit = erased ? 1 : 0;
                start = p;
                while (p < length && !Same(a, b, shift, p) && (b.Opaque[p] == 0) == erased)
                {
                    p++;
                }

                WriteInt(output, ((p - start) << 1) | erasedBit);
                for (int i = start; i < p && !erased; i++)
                {
                    output.WriteByte(b.Pixels[i]);
                }
            }
        }

        private static int Differences(OriginalSprite a, OriginalSprite b, byte[] shift)
        {
            int count = 0;
            for (int i = 0; i < a.Pixels.Length; i++)
            {
                if (!Same(a, b, shift, i))
                {
                    count++;
                }
            }

            return count;
        }

        private static bool Same(OriginalSprite a, OriginalSprite b, byte[] shift, int i)
        {
            if (a.Opaque[i] == 0 || b.Opaque[i] == 0)
            {
                return a.Opaque[i] == b.Opaque[i];
            }

            byte before = a.Pixels[i];
            byte shifted = shift == null ? before : shift[before];
            return shifted == b.Pixels[i];
        }

        private static byte[] Shift(params (int First, int Last, int To)[] ramps)
        {
            var map = new byte[256];
            for (int i = 0; i < map.Length; i++)
            {
                map[i] = (byte)i;
            }

            foreach ((int first, int last, int to) in ramps)
            {
                for (int i = first; i <= last; i++)
                {
                    map[i] = (byte)(to == 160 ? to : to + i - first); // tribe 7's four darkest shades became one
                }
            }

            return map;
        }

        private static void WriteInt(Stream output, int value)
        {
            for (; value > 0x7f; value >>= 7)
            {
                output.WriteByte((byte)(value | 0x80));
            }

            output.WriteByte((byte)value);
        }

        private static int ReadInt(byte[] patch, ref int at, string sourceName)
        {
            int start = at, value = 0;
            for (int shift = 0; shift < 28; shift += 7)
            {
                byte b = Next(patch, ref at, sourceName);
                value |= (b & 0x7f) << shift;
                if (b < 0x80)
                {
                    return value;
                }
            }

            throw new OriginalFormatException(sourceName, start, "a number is too long");
        }

        private static byte Next(byte[] patch, ref int at, string sourceName) =>
            at < patch.Length ? patch[at++] : throw new OriginalFormatException(sourceName, at, "the patch ends too soon");
    }
}
