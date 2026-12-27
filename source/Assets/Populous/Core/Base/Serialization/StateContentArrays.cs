using System;

namespace Populous.Core.Serialization
{
    /// <summary>
    /// State sized by a list of content (per tribe × per building, per spell…), for saves that outlive the content: the save
    /// may hold fewer entries per row than this build's content, because definitions were added at the end of the list since.
    /// Rows are row-major (row × columns); the columns this build added keep the values the match was built with. More saved
    /// columns than the content has cannot be converted.
    /// </summary>
    public static class StateContentArrays
    {
        /// <summary>The number of saved columns of a table of <paramref name="rows"/> rows filling <paramref name="length"/> values now.</summary>
        public static int ReadColumns(this StateReader reader, int length, int rows)
        {
            if (rows <= 0 || length % rows != 0)
            {
                throw new ArgumentException("a table of " + length + " values does not have " + rows + " rows");
            }

            int count = reader.ReadInt();
            int columns = length / rows;
            if (count < 0 || count % rows != 0 || count / rows > columns)
            {
                throw new StateFormatException("a table of " + count + " values does not fit " + rows + " rows of at most " + columns
                    + " (content removed since the save?)");
            }

            return count / rows;
        }

        /// <summary>Reads what <c>AddArray</c> wrote into <paramref name="into"/> (<paramref name="rows"/> rows), saved with as many or fewer columns.</summary>
        public static void ReadRows(this StateReader reader, Span<int> into, int rows)
        {
            int saved = reader.ReadColumns(into.Length, rows);
            int columns = into.Length / rows;
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < saved; c++)
                {
                    into[(r * columns) + c] = reader.ReadInt();
                }
            }
        }

        /// <summary>Reads what <c>AddArray</c> wrote into <paramref name="into"/> (<paramref name="rows"/> rows), saved with as many or fewer columns.</summary>
        public static void ReadRows(this StateReader reader, Span<bool> into, int rows)
        {
            int saved = reader.ReadColumns(into.Length, rows);
            int columns = into.Length / rows;
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < saved; c++)
                {
                    into[(r * columns) + c] = reader.ReadBool();
                }
            }
        }

        /// <summary>Reads what <c>AddArray</c> wrote into <paramref name="into"/> (<paramref name="rows"/> rows), saved with as many or fewer columns.</summary>
        public static void ReadRows(this StateReader reader, Span<long> into, int rows)
        {
            int saved = reader.ReadColumns(into.Length, rows);
            int columns = into.Length / rows;
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < saved; c++)
                {
                    into[(r * columns) + c] = reader.ReadLong();
                }
            }
        }
    }
}
