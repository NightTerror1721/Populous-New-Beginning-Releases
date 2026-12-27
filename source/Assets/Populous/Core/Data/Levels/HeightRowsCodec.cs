using System;
using System.Text;
using BinJson2;
using Populous.Core.Spatial;
using Populous.Data.Content;

namespace Populous.Data.Levels
{
    /// <summary>
    /// Heights as text for the JSON source (plan F2, Q4): N rows, one per Z line, each N space-separated decimals.
    /// A terrain change then shows as a few changed rows in a diff. Parsing is by hand (no culture rules).
    /// </summary>
    public static class HeightRowsCodec
    {
        /// <summary>The rows of a height map.</summary>
        public static BJArray Encode(TerrainHeights heights)
        {
            if (heights == null)
            {
                throw new ArgumentNullException(nameof(heights));
            }

            int side = heights.Side;
            ReadOnlySpan<ushort> values = heights.Values;
            var rows = new BJArray(side);
            var line = new StringBuilder(side * 4);
            for (int z = 0; z < side; z++)
            {
                line.Clear();
                for (int x = 0; x < side; x++)
                {
                    if (x > 0)
                    {
                        line.Append(' ');
                    }

                    AppendNumber(line, values[(z * side) + x]);
                }

                rows.Add(line.ToString());
            }

            return rows;
        }

        /// <summary>Reads rows back. Checks N rows × N values, the map size and the height range.</summary>
        /// <exception cref="ContentFormatException">Path of the bad row, e.g. <c>map.heights[3]</c>.</exception>
        public static TerrainHeights Decode(BJArray rows, MapSize size, string path)
        {
            int side = (int)size;
            if (rows.Count != side)
            {
                throw new ContentFormatException(path, "a " + side + " map needs " + side + " rows of heights, got " + rows.Count);
            }

            var values = new ushort[side * side];
            for (int z = 0; z < side; z++)
            {
                string rowPath = DomFields.Index(path, z);
                string row = DomFields.AsString(rows[z], rowPath);
                int x = 0;
                int i = 0;
                while (i < row.Length)
                {
                    if (row[i] == ' ')
                    {
                        i++;
                        continue;
                    }

                    if (x >= side)
                    {
                        throw new ContentFormatException(rowPath, "more than " + side + " heights in the row");
                    }

                    int value = 0;
                    int digits = 0;
                    while (i < row.Length && row[i] != ' ')
                    {
                        char c = row[i];
                        if (c < '0' || c > '9' || digits >= 5)
                        {
                            throw new ContentFormatException(rowPath, "height " + (x + 1) + " is not a whole number 0 … " + TerrainHeights.MaxHeight);
                        }

                        value = (value * 10) + (c - '0');
                        digits++;
                        i++;
                    }

                    if (value > TerrainHeights.MaxHeight)
                    {
                        throw new ContentFormatException(rowPath, "height " + value + " at x = " + x + " is above " + TerrainHeights.MaxHeight);
                    }

                    values[(z * side) + x] = (ushort)value;
                    x++;
                }

                if (x != side)
                {
                    throw new ContentFormatException(rowPath, "the row has " + x + " heights, the map needs " + side);
                }
            }

            return new TerrainHeights(size, values);
        }

        private static void AppendNumber(StringBuilder line, int value)
        {
            if (value >= 10)
            {
                AppendNumber(line, value / 10);
            }

            line.Append((char)('0' + (value % 10)));
        }
    }
}
