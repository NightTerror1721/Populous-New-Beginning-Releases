using System;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;

namespace Populous.Core.Serialization
{
    /// <summary>Save codecs of the small immutable Core values (plan F17.3): each field by hand.</summary>
    public static class StateCoreTypes
    {
        /// <summary>Writes an id as its packed value.</summary>
        public static void Add(this StateWriter writer, EntityId value) => writer.Add(value.Raw);

        /// <summary>Reads an id; a value no allocator can produce throws <see cref="StateFormatException"/>.</summary>
        public static EntityId ReadEntityId(this StateReader reader)
        {
            ulong raw = reader.ReadULong();
            if (!EntityId.TryFromRaw(raw, out EntityId id))
            {
                throw new StateFormatException("0x" + raw.ToString("x") + " is not an entity id");
            }

            return id;
        }

        /// <summary>Writes a tribe.</summary>
        public static void Add(this StateWriter writer, TribeId value) => writer.Add(value.Raw);

        /// <summary>Reads a tribe.</summary>
        public static TribeId ReadTribeId(this StateReader reader)
        {
            byte raw = reader.ReadByte();
            if (raw > TribeId.MaxTribes)
            {
                throw new StateFormatException(raw + " is not a tribe");
            }

            return TribeId.FromRaw(raw);
        }

        /// <summary>Writes a world position.</summary>
        public static void Add(this StateWriter writer, WorldCoord value)
        {
            writer.Add(value.RawX);
            writer.Add(value.RawZ);
        }

        /// <summary>Reads a world position.</summary>
        public static WorldCoord ReadWorldCoord(this StateReader reader)
        {
            int x = reader.ReadInt();
            return WorldCoord.FromRaw(x, reader.ReadInt());
        }

        /// <summary>Writes an angle.</summary>
        public static void Add(this StateWriter writer, Angle value) => writer.Add(value.Steps);

        /// <summary>Reads an angle.</summary>
        public static Angle ReadAngle(this StateReader reader) => Angle.FromSteps(reader.ReadInt());

        /// <summary>Writes an array that may be null: -1 for null, else the count, then each value.</summary>
        public static void AddArray(this StateWriter writer, EntityId[] values)
        {
            if (values == null)
            {
                writer.Add(-1);
                return;
            }

            writer.AddArray(new ReadOnlySpan<EntityId>(values));
        }

        /// <summary>Writes the count, then each id.</summary>
        public static void AddArray(this StateWriter writer, ReadOnlySpan<EntityId> values)
        {
            writer.Add(values.Length);
            for (int i = 0; i < values.Length; i++)
            {
                writer.Add(values[i]);
            }
        }

        /// <summary>Reads ids into <paramref name="into"/>, which must have their count.</summary>
        public static void ReadArray(this StateReader reader, Span<EntityId> into)
        {
            ExpectCount(reader, into.Length);
            for (int i = 0; i < into.Length; i++)
            {
                into[i] = reader.ReadEntityId();
            }
        }

        /// <summary>Reads ids, giving <paramref name="array"/> their count (null stays null) (at most <paramref name="max"/>).</summary>
        public static void ReadArray(this StateReader reader, ref EntityId[] array, int max)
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
                array = new EntityId[count];
            }

            for (int i = 0; i < count; i++)
            {
                array[i] = reader.ReadEntityId();
            }
        }

        /// <summary>Writes an array that may be null: -1 for null, else the count, then each value.</summary>
        public static void AddArray(this StateWriter writer, TribeId[] values)
        {
            if (values == null)
            {
                writer.Add(-1);
                return;
            }

            writer.AddArray(new ReadOnlySpan<TribeId>(values));
        }

        /// <summary>Writes the count, then each tribe.</summary>
        public static void AddArray(this StateWriter writer, ReadOnlySpan<TribeId> values)
        {
            writer.Add(values.Length);
            for (int i = 0; i < values.Length; i++)
            {
                writer.Add(values[i]);
            }
        }

        /// <summary>Reads tribes into <paramref name="into"/>, which must have their count.</summary>
        public static void ReadArray(this StateReader reader, Span<TribeId> into)
        {
            ExpectCount(reader, into.Length);
            for (int i = 0; i < into.Length; i++)
            {
                into[i] = reader.ReadTribeId();
            }
        }

        /// <summary>Reads tribes, giving <paramref name="array"/> their count (null stays null) (at most <paramref name="max"/>).</summary>
        public static void ReadArray(this StateReader reader, ref TribeId[] array, int max)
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
                array = new TribeId[count];
            }

            for (int i = 0; i < count; i++)
            {
                array[i] = reader.ReadTribeId();
            }
        }

        /// <summary>Writes a cell.</summary>
        public static void Add(this StateWriter writer, CellCoord value)
        {
            writer.Add(value.X);
            writer.Add(value.Z);
        }

        /// <summary>Reads a cell.</summary>
        public static CellCoord ReadCellCoord(this StateReader reader)
        {
            int x = reader.ReadInt();
            return new CellCoord(x, reader.ReadInt());
        }

        /// <summary>Writes an array that may be null: -1 for null, else the count, then each value.</summary>
        public static void AddArray(this StateWriter writer, CellCoord[] values)
        {
            if (values == null)
            {
                writer.Add(-1);
                return;
            }

            writer.AddArray(new ReadOnlySpan<CellCoord>(values));
        }

        /// <summary>Writes the count, then each cell.</summary>
        public static void AddArray(this StateWriter writer, ReadOnlySpan<CellCoord> values)
        {
            writer.Add(values.Length);
            for (int i = 0; i < values.Length; i++)
            {
                writer.Add(values[i]);
            }
        }

        /// <summary>Reads cells into <paramref name="into"/>, which must have their count.</summary>
        public static void ReadArray(this StateReader reader, Span<CellCoord> into)
        {
            ExpectCount(reader, into.Length);
            for (int i = 0; i < into.Length; i++)
            {
                into[i] = reader.ReadCellCoord();
            }
        }

        /// <summary>Reads cells, giving <paramref name="array"/> their count (null stays null) (at most <paramref name="max"/>).</summary>
        public static void ReadArray(this StateReader reader, ref CellCoord[] array, int max)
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
                array = new CellCoord[count];
            }

            for (int i = 0; i < count; i++)
            {
                array[i] = reader.ReadCellCoord();
            }
        }

        /// <summary>Reads a count that must be <paramref name="expected"/> (arrays of fixed size).</summary>
        public static void ExpectCount(this StateReader reader, int expected)
        {
            int count = reader.ReadCount(expected);
            if (count != expected)
            {
                throw new StateFormatException("expected " + expected + " values, found " + count);
            }
        }
    }
}
