using System;
using System.Collections.Generic;
using BinJson2;
using Populous.Core.Spatial;
using Populous.Data.Content;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// <see cref="FootprintDefinition"/> ⇄ DOM (plan F9, D1). A footprint is an id, a legend (one character per set of
    /// cell flags, '.' = outside) and 1 or 4 shapes; a shape has its size, anchor, points and one string per row
    /// (<c>rows[z]</c>, character x). Legend characters are chosen from a fixed table so the same flags always read the same.
    /// </summary>
    internal static class FootprintDom
    {
        private static readonly string[] FootprintKeys = { "id", "legend", "shapes" };
        private static readonly string[] ShapeKeys = { "size", "anchor", "spawn", "entrance", "chimney", "smoke", "attach", "rows" };
        private static readonly string[] FlagNames = { "body", "level", "clear", "entrance", "coast", "sea-level", "rear", "launch" };

        // Preferred characters for the flag sets the original's shapes use; anything else gets the next free letter.
        private static readonly (FootprintCellFlags Flags, char Symbol)[] Preferred =
        {
            (FootprintCellFlags.Clear, '-'),
            (FootprintCellFlags.Clear | FootprintCellFlags.Level, '+'),
            (FootprintCellFlags.Body | FootprintCellFlags.Level, '#'),
            (FootprintCellFlags.Body, '='),
            (FootprintCellFlags.Entrance | FootprintCellFlags.Clear | FootprintCellFlags.Level, 'D'),
            (FootprintCellFlags.Entrance | FootprintCellFlags.Clear, 'd'),
            (FootprintCellFlags.Rear | FootprintCellFlags.Clear | FootprintCellFlags.Level, 'R'),
            (FootprintCellFlags.Rear | FootprintCellFlags.Clear, 'r'),
            (FootprintCellFlags.Body | FootprintCellFlags.Level | FootprintCellFlags.Coast, 'c'),
            (FootprintCellFlags.Clear | FootprintCellFlags.Level | FootprintCellFlags.SeaLevel, '~'),
            (FootprintCellFlags.Body | FootprintCellFlags.Level | FootprintCellFlags.Coast | FootprintCellFlags.SeaLevel, 'w'),
        };

        private const string Spare = "ABCEFGHIJKLMNOPQSTUVXYZ";

        internal static BJObject ToDom(FootprintDefinition footprint)
        {
            var symbols = new Dictionary<FootprintCellFlags, char>();
            var order = new List<FootprintCellFlags>();
            foreach (FootprintShape shape in footprint.Shapes)
            {
                for (int z = 0; z < shape.Depth; z++)
                {
                    for (int x = 0; x < shape.Width; x++)
                    {
                        FootprintCellFlags flags = shape[x, z];
                        if (flags != FootprintCellFlags.None && !symbols.ContainsKey(flags))
                        {
                            symbols.Add(flags, SymbolFor(flags, symbols));
                            order.Add(flags);
                        }
                    }
                }
            }

            var dom = new BJObject();
            dom.Add("id", footprint.Id);
            var legend = new BJObject();
            foreach (FootprintCellFlags flags in order)
            {
                var names = new BJArray(4);
                for (int i = 0; i < FlagNames.Length; i++)
                {
                    if (((int)flags & (1 << i)) != 0)
                    {
                        names.Add(FlagNames[i]);
                    }
                }

                legend.Add(symbols[flags].ToString(), names);
            }

            dom.Add("legend", legend);
            var shapes = new BJArray(footprint.Shapes.Count);
            foreach (FootprintShape shape in footprint.Shapes)
            {
                var shapeDom = new BJObject();
                shapeDom.Add("size", Pair(shape.Width, shape.Depth));
                shapeDom.Add("anchor", Pair(shape.Anchor.X, shape.Anchor.Z));
                shapeDom.Add("spawn", Pair(shape.Spawn.X, shape.Spawn.Z));
                shapeDom.Add("entrance", Pair(shape.Entrance.X, shape.Entrance.Z));
                shapeDom.Add("chimney", Pair(shape.Chimney.X, shape.Chimney.Z));
                var smoke = new BJArray(shape.SmokePoints.Count);
                foreach (FootprintPoint point in shape.SmokePoints)
                {
                    if (point.Size == 0)
                    {
                        smoke.Add(Pair(point.X, point.Z));
                        continue;
                    }

                    // x, z and the point's fire size (SHAPES.DAT middle byte + 1).
                    var triple = new BJArray(3);
                    triple.Add(point.X);
                    triple.Add(point.Z);
                    triple.Add(point.Size);
                    smoke.Add(triple);
                }

                shapeDom.Add("smoke", smoke);
                if (shape.AttachPoints.Count > 0)
                {
                    var attach = new BJArray(shape.AttachPoints.Count);
                    for (int i = 0; i < shape.AttachPoints.Count; i++)
                    {
                        var triple = new BJArray(3);
                        triple.Add(shape.AttachPoints[i].X);
                        triple.Add(shape.AttachPoints[i].Z);
                        triple.Add(shape.AttachHeights[i]);
                        attach.Add(triple);
                    }

                    shapeDom.Add("attach", attach);
                }
                var rows = new BJArray(shape.Depth);
                var row = new char[shape.Width];
                for (int z = 0; z < shape.Depth; z++)
                {
                    for (int x = 0; x < shape.Width; x++)
                    {
                        FootprintCellFlags flags = shape[x, z];
                        row[x] = flags == FootprintCellFlags.None ? '.' : symbols[flags];
                    }

                    rows.Add(new string(row));
                }

                shapeDom.Add("rows", rows);
                shapes.Add(shapeDom);
            }

            dom.Add("shapes", shapes);
            return dom;
        }

        internal static FootprintDefinition FromDom(BJObject dom, string path, ContentTrust trust)
        {
            DomFields.CheckKeys(dom, path, trust, FootprintKeys);
            string id = DomFields.RequiredString(dom, "id", path);
            BJObject legendDom = DomFields.RequiredObject(dom, "legend", path);
            string legendPath = DomFields.Path(path, "legend");
            var legend = new Dictionary<char, FootprintCellFlags>();
            for (int i = 0; i < legendDom.Count; i++)
            {
                string key = legendDom.KeyAt(i);
                string keyPath = DomFields.Path(legendPath, key);
                if (key.Length != 1 || key[0] == '.')
                {
                    throw new ContentFormatException(keyPath, "a legend key is one character other than '.'");
                }

                BJArray names = DomFields.AsArray(legendDom.ValueAt(i), keyPath);
                FootprintCellFlags flags = FootprintCellFlags.None;
                for (int n = 0; n < names.Count; n++)
                {
                    string name = DomFields.AsString(names[n], DomFields.Index(keyPath, n));
                    int bit = Array.IndexOf(FlagNames, name);
                    if (bit < 0)
                    {
                        throw new ContentFormatException(DomFields.Index(keyPath, n), "unknown footprint flag \"" + name + "\"");
                    }

                    flags |= (FootprintCellFlags)(1 << bit);
                }

                legend.Add(key[0], flags);
            }

            BJArray shapesDom = DomFields.RequiredArray(dom, "shapes", path);
            var shapes = new FootprintShape[shapesDom.Count];
            for (int s = 0; s < shapes.Length; s++)
            {
                string shapePath = DomFields.Index(DomFields.Path(path, "shapes"), s);
                BJObject shapeDom = DomFields.AsObject(shapesDom[s], shapePath);
                DomFields.CheckKeys(shapeDom, shapePath, trust, ShapeKeys);
                ReadPair(shapeDom, "size", shapePath, out int width, out int depth);
                ReadPair(shapeDom, "anchor", shapePath, out int ax, out int az);
                BJArray rowsDom = DomFields.RequiredArray(shapeDom, "rows", shapePath);
                if (rowsDom.Count != depth)
                {
                    throw new ContentFormatException(DomFields.Path(shapePath, "rows"), depth + " rows expected, got " + rowsDom.Count);
                }

                var cells = new FootprintCellFlags[Math.Max(0, width) * Math.Max(0, depth)];
                for (int z = 0; z < rowsDom.Count; z++)
                {
                    string rowPath = DomFields.Index(DomFields.Path(shapePath, "rows"), z);
                    string row = DomFields.AsString(rowsDom[z], rowPath);
                    if (row.Length != width)
                    {
                        throw new ContentFormatException(rowPath, width + " characters expected, got " + row.Length);
                    }

                    for (int x = 0; x < width; x++)
                    {
                        if (row[x] == '.')
                        {
                            continue;
                        }

                        if (!legend.TryGetValue(row[x], out FootprintCellFlags flags))
                        {
                            throw new ContentFormatException(rowPath, "'" + row[x] + "' is not in the legend");
                        }

                        cells[x + (z * width)] = flags;
                    }
                }

                var smoke = new List<FootprintPoint>();
                BJArray smokeDom = DomFields.OptionalArray(shapeDom, "smoke", shapePath);
                for (int i = 0; smokeDom != null && i < smokeDom.Count; i++)
                {
                    smoke.Add(SmokePoint(smokeDom[i], DomFields.Index(DomFields.Path(shapePath, "smoke"), i)));
                }

                var attachPoints = new List<FootprintPoint>();
                var attachHeights = new List<int>();
                BJArray attachDom = DomFields.OptionalArray(shapeDom, "attach", shapePath);
                for (int i = 0; attachDom != null && i < attachDom.Count; i++)
                {
                    // [x, z, height]: attach point from the anchor cell's centre and its height (plan F9.18).
                    string itemPath = DomFields.Index(DomFields.Path(shapePath, "attach"), i);
                    BJArray item = DomFields.AsArray(attachDom[i], itemPath);
                    if (item.Count != 3)
                    {
                        throw new ContentFormatException(itemPath, "three numbers expected");
                    }

                    attachPoints.Add(new FootprintPoint(DomFields.AsInt(item[0], DomFields.Index(itemPath, 0)), DomFields.AsInt(item[1], DomFields.Index(itemPath, 1))));
                    attachHeights.Add(DomFields.AsInt(item[2], DomFields.Index(itemPath, 2)));
                }

                FootprintPoint spawn = OptionalPoint(shapeDom, "spawn", shapePath);
                FootprintPoint entrance = OptionalPoint(shapeDom, "entrance", shapePath);
                FootprintPoint chimney = shapeDom.ContainsKey("chimney") ? OptionalPoint(shapeDom, "chimney", shapePath) : spawn;
                shapes[s] = Wrap(shapePath, () => new FootprintShape(width, depth, new CellCoord(ax, az), spawn, entrance, chimney, smoke, cells, attachPoints,
                    attachHeights));
            }

            return Wrap(path, () => new FootprintDefinition(id, shapes));
        }

        private static char SymbolFor(FootprintCellFlags flags, Dictionary<FootprintCellFlags, char> taken)
        {
            foreach ((FootprintCellFlags Flags, char Symbol) entry in Preferred)
            {
                if (entry.Flags == flags)
                {
                    return entry.Symbol;
                }
            }

            foreach (char c in Spare)
            {
                if (!taken.ContainsValue(c))
                {
                    return c;
                }
            }

            throw new ArgumentException("too many different cell kinds in one footprint");
        }

        private static BJArray Pair(int a, int b)
        {
            var array = new BJArray(2);
            array.Add(a);
            array.Add(b);
            return array;
        }

        private static void ReadPair(BJObject dom, string key, string path, out int a, out int b)
        {
            string pairPath = DomFields.Path(path, key);
            BJArray array = DomFields.RequiredArray(dom, key, path);
            if (array.Count != 2)
            {
                throw new ContentFormatException(pairPath, "two numbers expected");
            }

            a = DomFields.AsInt(array[0], DomFields.Index(pairPath, 0));
            b = DomFields.AsInt(array[1], DomFields.Index(pairPath, 1));
        }

        private static FootprintPoint OptionalPoint(BJObject dom, string key, string path)
        {
            if (!dom.ContainsKey(key))
            {
                return default;
            }

            ReadPair(dom, key, path, out int x, out int z);
            return new FootprintPoint(x, z);
        }

        private static FootprintPoint Point(in BJValue value, string path)
        {
            BJArray array = DomFields.AsArray(value, path);
            if (array.Count != 2)
            {
                throw new ContentFormatException(path, "two numbers expected");
            }

            return new FootprintPoint(DomFields.AsInt(array[0], DomFields.Index(path, 0)), DomFields.AsInt(array[1], DomFields.Index(path, 1)));
        }

        // A smoke point: [x, z] or [x, z, fire size].
        private static FootprintPoint SmokePoint(in BJValue value, string path)
        {
            BJArray array = DomFields.AsArray(value, path);
            if (array.Count != 2 && array.Count != 3)
            {
                throw new ContentFormatException(path, "two or three numbers expected");
            }

            int size = array.Count == 3 ? DomFields.AsInt(array[2], DomFields.Index(path, 2)) : 0;
            if (size < 0)
            {
                throw new ContentFormatException(DomFields.Index(path, 2), "a fire size is 0 or more");
            }

            return new FootprintPoint(DomFields.AsInt(array[0], DomFields.Index(path, 0)), DomFields.AsInt(array[1], DomFields.Index(path, 1)), size);
        }

        private static T Wrap<T>(string path, Func<T> build)
        {
            try
            {
                return build();
            }
            catch (ArgumentException e)
            {
                throw new ContentFormatException(path, e.Message, e);
            }
        }
    }
}
