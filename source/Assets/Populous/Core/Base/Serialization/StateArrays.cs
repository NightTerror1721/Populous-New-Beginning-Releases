using System;

namespace Populous.Core.Serialization
{
    /// <summary>
    /// Arrays of plain values in a save (plan F17.3): the count, then each value. <c>ReadArray(span)</c> fills an array
    /// of fixed size (per tribe, per cell) and refuses another count; <c>ReadArray(ref array)</c> resizes a growable one.
    /// </summary>
    public static class StateArrays
    {
        /// <summary>Writes an array that may be null: -1 for null, else the count, then each value.</summary>
        public static void AddArray(this StateWriter writer, int[] values)
        {
            if (values == null)
            {
                writer.Add(-1);
                return;
            }

            writer.AddArray(new ReadOnlySpan<int>(values));
        }

        /// <summary>Writes the count, then each value.</summary>
        public static void AddArray(this StateWriter writer, ReadOnlySpan<int> values)
        {
            writer.Add(values.Length);
            for (int i = 0; i < values.Length; i++)
            {
                writer.Add(values[i]);
            }
        }

        /// <summary>Reads values written by <see cref="AddArray(StateWriter, ReadOnlySpan{int})"/> into <paramref name="into"/>, which must have their count.</summary>
        public static void ReadArray(this StateReader reader, Span<int> into)
        {
            int count = reader.ReadCount(into.Length);
            if (count != into.Length)
            {
                throw new StateFormatException("expected " + into.Length + " values, found " + count);
            }

            for (int i = 0; i < count; i++)
            {
                into[i] = reader.ReadInt();
            }
        }

        /// <summary>Reads values written by <see cref="AddArray(StateWriter, ReadOnlySpan{int})"/>, giving <paramref name="array"/> their count (null stays null) (at most <paramref name="max"/>).</summary>
        public static void ReadArray(this StateReader reader, ref int[] array, int max)
        {
            int count = reader.ReadInt();
            if (count == -1)
            {
                array = null;
                return;
            }

            if (count < 0 || count > max)
            {
                throw new StateFormatException("count " + count + " is outside 0…" + max);
            }
            if (array == null || array.Length != count)
            {
                array = new int[count];
            }

            for (int i = 0; i < count; i++)
            {
                array[i] = reader.ReadInt();
            }
        }

        /// <summary>Writes an array that may be null: -1 for null, else the count, then each value.</summary>
        public static void AddArray(this StateWriter writer, uint[] values)
        {
            if (values == null)
            {
                writer.Add(-1);
                return;
            }

            writer.AddArray(new ReadOnlySpan<uint>(values));
        }

        /// <summary>Writes the count, then each value.</summary>
        public static void AddArray(this StateWriter writer, ReadOnlySpan<uint> values)
        {
            writer.Add(values.Length);
            for (int i = 0; i < values.Length; i++)
            {
                writer.Add(values[i]);
            }
        }

        /// <summary>Reads values written by <see cref="AddArray(StateWriter, ReadOnlySpan{uint})"/> into <paramref name="into"/>, which must have their count.</summary>
        public static void ReadArray(this StateReader reader, Span<uint> into)
        {
            int count = reader.ReadCount(into.Length);
            if (count != into.Length)
            {
                throw new StateFormatException("expected " + into.Length + " values, found " + count);
            }

            for (int i = 0; i < count; i++)
            {
                into[i] = reader.ReadUInt();
            }
        }

        /// <summary>Reads values written by <see cref="AddArray(StateWriter, ReadOnlySpan{uint})"/>, giving <paramref name="array"/> their count (null stays null) (at most <paramref name="max"/>).</summary>
        public static void ReadArray(this StateReader reader, ref uint[] array, int max)
        {
            int count = reader.ReadInt();
            if (count == -1)
            {
                array = null;
                return;
            }

            if (count < 0 || count > max)
            {
                throw new StateFormatException("count " + count + " is outside 0…" + max);
            }
            if (array == null || array.Length != count)
            {
                array = new uint[count];
            }

            for (int i = 0; i < count; i++)
            {
                array[i] = reader.ReadUInt();
            }
        }

        /// <summary>Writes an array that may be null: -1 for null, else the count, then each value.</summary>
        public static void AddArray(this StateWriter writer, long[] values)
        {
            if (values == null)
            {
                writer.Add(-1);
                return;
            }

            writer.AddArray(new ReadOnlySpan<long>(values));
        }

        /// <summary>Writes the count, then each value.</summary>
        public static void AddArray(this StateWriter writer, ReadOnlySpan<long> values)
        {
            writer.Add(values.Length);
            for (int i = 0; i < values.Length; i++)
            {
                writer.Add(values[i]);
            }
        }

        /// <summary>Reads values written by <see cref="AddArray(StateWriter, ReadOnlySpan{long})"/> into <paramref name="into"/>, which must have their count.</summary>
        public static void ReadArray(this StateReader reader, Span<long> into)
        {
            int count = reader.ReadCount(into.Length);
            if (count != into.Length)
            {
                throw new StateFormatException("expected " + into.Length + " values, found " + count);
            }

            for (int i = 0; i < count; i++)
            {
                into[i] = reader.ReadLong();
            }
        }

        /// <summary>Reads values written by <see cref="AddArray(StateWriter, ReadOnlySpan{long})"/>, giving <paramref name="array"/> their count (null stays null) (at most <paramref name="max"/>).</summary>
        public static void ReadArray(this StateReader reader, ref long[] array, int max)
        {
            int count = reader.ReadInt();
            if (count == -1)
            {
                array = null;
                return;
            }

            if (count < 0 || count > max)
            {
                throw new StateFormatException("count " + count + " is outside 0…" + max);
            }
            if (array == null || array.Length != count)
            {
                array = new long[count];
            }

            for (int i = 0; i < count; i++)
            {
                array[i] = reader.ReadLong();
            }
        }

        /// <summary>Writes an array that may be null: -1 for null, else the count, then each value.</summary>
        public static void AddArray(this StateWriter writer, ulong[] values)
        {
            if (values == null)
            {
                writer.Add(-1);
                return;
            }

            writer.AddArray(new ReadOnlySpan<ulong>(values));
        }

        /// <summary>Writes the count, then each value.</summary>
        public static void AddArray(this StateWriter writer, ReadOnlySpan<ulong> values)
        {
            writer.Add(values.Length);
            for (int i = 0; i < values.Length; i++)
            {
                writer.Add(values[i]);
            }
        }

        /// <summary>Reads values written by <see cref="AddArray(StateWriter, ReadOnlySpan{ulong})"/> into <paramref name="into"/>, which must have their count.</summary>
        public static void ReadArray(this StateReader reader, Span<ulong> into)
        {
            int count = reader.ReadCount(into.Length);
            if (count != into.Length)
            {
                throw new StateFormatException("expected " + into.Length + " values, found " + count);
            }

            for (int i = 0; i < count; i++)
            {
                into[i] = reader.ReadULong();
            }
        }

        /// <summary>Reads values written by <see cref="AddArray(StateWriter, ReadOnlySpan{ulong})"/>, giving <paramref name="array"/> their count (null stays null) (at most <paramref name="max"/>).</summary>
        public static void ReadArray(this StateReader reader, ref ulong[] array, int max)
        {
            int count = reader.ReadInt();
            if (count == -1)
            {
                array = null;
                return;
            }

            if (count < 0 || count > max)
            {
                throw new StateFormatException("count " + count + " is outside 0…" + max);
            }
            if (array == null || array.Length != count)
            {
                array = new ulong[count];
            }

            for (int i = 0; i < count; i++)
            {
                array[i] = reader.ReadULong();
            }
        }

        /// <summary>Writes an array that may be null: -1 for null, else the count, then each value.</summary>
        public static void AddArray(this StateWriter writer, ushort[] values)
        {
            if (values == null)
            {
                writer.Add(-1);
                return;
            }

            writer.AddArray(new ReadOnlySpan<ushort>(values));
        }

        /// <summary>Writes the count, then each value.</summary>
        public static void AddArray(this StateWriter writer, ReadOnlySpan<ushort> values)
        {
            writer.Add(values.Length);
            for (int i = 0; i < values.Length; i++)
            {
                writer.Add(values[i]);
            }
        }

        /// <summary>Reads values written by <see cref="AddArray(StateWriter, ReadOnlySpan{ushort})"/> into <paramref name="into"/>, which must have their count.</summary>
        public static void ReadArray(this StateReader reader, Span<ushort> into)
        {
            int count = reader.ReadCount(into.Length);
            if (count != into.Length)
            {
                throw new StateFormatException("expected " + into.Length + " values, found " + count);
            }

            for (int i = 0; i < count; i++)
            {
                into[i] = reader.ReadUShort();
            }
        }

        /// <summary>Reads values written by <see cref="AddArray(StateWriter, ReadOnlySpan{ushort})"/>, giving <paramref name="array"/> their count (null stays null) (at most <paramref name="max"/>).</summary>
        public static void ReadArray(this StateReader reader, ref ushort[] array, int max)
        {
            int count = reader.ReadInt();
            if (count == -1)
            {
                array = null;
                return;
            }

            if (count < 0 || count > max)
            {
                throw new StateFormatException("count " + count + " is outside 0…" + max);
            }
            if (array == null || array.Length != count)
            {
                array = new ushort[count];
            }

            for (int i = 0; i < count; i++)
            {
                array[i] = reader.ReadUShort();
            }
        }

        /// <summary>Writes an array that may be null: -1 for null, else the count, then each value.</summary>
        public static void AddArray(this StateWriter writer, bool[] values)
        {
            if (values == null)
            {
                writer.Add(-1);
                return;
            }

            writer.AddArray(new ReadOnlySpan<bool>(values));
        }

        /// <summary>Writes the count, then each value.</summary>
        public static void AddArray(this StateWriter writer, ReadOnlySpan<bool> values)
        {
            writer.Add(values.Length);
            for (int i = 0; i < values.Length; i++)
            {
                writer.Add(values[i]);
            }
        }

        /// <summary>Reads values written by <see cref="AddArray(StateWriter, ReadOnlySpan{bool})"/> into <paramref name="into"/>, which must have their count.</summary>
        public static void ReadArray(this StateReader reader, Span<bool> into)
        {
            int count = reader.ReadCount(into.Length);
            if (count != into.Length)
            {
                throw new StateFormatException("expected " + into.Length + " values, found " + count);
            }

            for (int i = 0; i < count; i++)
            {
                into[i] = reader.ReadBool();
            }
        }

        /// <summary>Reads values written by <see cref="AddArray(StateWriter, ReadOnlySpan{bool})"/>, giving <paramref name="array"/> their count (null stays null) (at most <paramref name="max"/>).</summary>
        public static void ReadArray(this StateReader reader, ref bool[] array, int max)
        {
            int count = reader.ReadInt();
            if (count == -1)
            {
                array = null;
                return;
            }

            if (count < 0 || count > max)
            {
                throw new StateFormatException("count " + count + " is outside 0…" + max);
            }
            if (array == null || array.Length != count)
            {
                array = new bool[count];
            }

            for (int i = 0; i < count; i++)
            {
                array[i] = reader.ReadBool();
            }
        }

        /// <summary>Writes an array that may be null: -1 for null, else the count, then each value.</summary>
        public static void AddArray(this StateWriter writer, short[] values)
        {
            if (values == null)
            {
                writer.Add(-1);
                return;
            }

            writer.AddArray(new ReadOnlySpan<short>(values));
        }

        /// <summary>Writes the count, then each value.</summary>
        public static void AddArray(this StateWriter writer, ReadOnlySpan<short> values)
        {
            writer.Add(values.Length);
            for (int i = 0; i < values.Length; i++)
            {
                writer.Add((ushort)values[i]);
            }
        }

        /// <summary>Reads values written by <see cref="AddArray(StateWriter, ReadOnlySpan{short})"/> into <paramref name="into"/>, which must have their count.</summary>
        public static void ReadArray(this StateReader reader, Span<short> into)
        {
            int count = reader.ReadCount(into.Length);
            if (count != into.Length)
            {
                throw new StateFormatException("expected " + into.Length + " values, found " + count);
            }

            for (int i = 0; i < count; i++)
            {
                into[i] = (short)reader.ReadUShort();
            }
        }

        /// <summary>Reads values written by <see cref="AddArray(StateWriter, ReadOnlySpan{short})"/>, giving <paramref name="array"/> their count (null stays null) (at most <paramref name="max"/>).</summary>
        public static void ReadArray(this StateReader reader, ref short[] array, int max)
        {
            int count = reader.ReadInt();
            if (count == -1)
            {
                array = null;
                return;
            }

            if (count < 0 || count > max)
            {
                throw new StateFormatException("count " + count + " is outside 0…" + max);
            }
            if (array == null || array.Length != count)
            {
                array = new short[count];
            }

            for (int i = 0; i < count; i++)
            {
                array[i] = (short)reader.ReadUShort();
            }
        }

        /// <summary>Writes an array that may be null: -1 for null, else the count, then each value.</summary>
        public static void AddArray(this StateWriter writer, sbyte[] values)
        {
            if (values == null)
            {
                writer.Add(-1);
                return;
            }

            writer.AddArray(new ReadOnlySpan<sbyte>(values));
        }

        /// <summary>Writes the count, then each value.</summary>
        public static void AddArray(this StateWriter writer, ReadOnlySpan<sbyte> values)
        {
            writer.Add(values.Length);
            for (int i = 0; i < values.Length; i++)
            {
                writer.Add((byte)values[i]);
            }
        }

        /// <summary>Reads values written by <see cref="AddArray(StateWriter, ReadOnlySpan{sbyte})"/> into <paramref name="into"/>, which must have their count.</summary>
        public static void ReadArray(this StateReader reader, Span<sbyte> into)
        {
            int count = reader.ReadCount(into.Length);
            if (count != into.Length)
            {
                throw new StateFormatException("expected " + into.Length + " values, found " + count);
            }

            for (int i = 0; i < count; i++)
            {
                into[i] = (sbyte)reader.ReadByte();
            }
        }

        /// <summary>Reads values written by <see cref="AddArray(StateWriter, ReadOnlySpan{sbyte})"/>, giving <paramref name="array"/> their count (null stays null) (at most <paramref name="max"/>).</summary>
        public static void ReadArray(this StateReader reader, ref sbyte[] array, int max)
        {
            int count = reader.ReadInt();
            if (count == -1)
            {
                array = null;
                return;
            }

            if (count < 0 || count > max)
            {
                throw new StateFormatException("count " + count + " is outside 0…" + max);
            }
            if (array == null || array.Length != count)
            {
                array = new sbyte[count];
            }

            for (int i = 0; i < count; i++)
            {
                array[i] = (sbyte)reader.ReadByte();
            }
        }

        /// <summary>Writes an array that may be null: -1 for null, else the count, then each value.</summary>
        public static void AddArray(this StateWriter writer, byte[] values)
        {
            if (values == null)
            {
                writer.Add(-1);
                return;
            }

            writer.AddArray(new ReadOnlySpan<byte>(values));
        }

        /// <summary>Writes the count, then each value.</summary>
        public static void AddArray(this StateWriter writer, ReadOnlySpan<byte> values)
        {
            writer.Add(values.Length);
            for (int i = 0; i < values.Length; i++)
            {
                writer.Add(values[i]);
            }
        }

        /// <summary>Reads values written by <see cref="AddArray(StateWriter, ReadOnlySpan{byte})"/> into <paramref name="into"/>, which must have their count.</summary>
        public static void ReadArray(this StateReader reader, Span<byte> into)
        {
            int count = reader.ReadCount(into.Length);
            if (count != into.Length)
            {
                throw new StateFormatException("expected " + into.Length + " values, found " + count);
            }

            for (int i = 0; i < count; i++)
            {
                into[i] = reader.ReadByte();
            }
        }

        /// <summary>Reads values written by <see cref="AddArray(StateWriter, ReadOnlySpan{byte})"/>, giving <paramref name="array"/> their count (null stays null) (at most <paramref name="max"/>).</summary>
        public static void ReadArray(this StateReader reader, ref byte[] array, int max)
        {
            int count = reader.ReadInt();
            if (count == -1)
            {
                array = null;
                return;
            }

            if (count < 0 || count > max)
            {
                throw new StateFormatException("count " + count + " is outside 0…" + max);
            }
            if (array == null || array.Length != count)
            {
                array = new byte[count];
            }

            for (int i = 0; i < count; i++)
            {
                array[i] = reader.ReadByte();
            }
        }
    }
}
