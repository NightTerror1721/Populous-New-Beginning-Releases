using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using Populous.Formats.Binary;

namespace Populous.Conversion.Models.Styles
{
    /// <summary>
    /// Building styles 5 … 8 (plan F19.4.3) from the original's object bank 2: each building keeps the faces of an original
    /// one with its points moved and its own roof tile, and the spy huts are models of ours. The record of style <c>s</c> for
    /// the first tribe's record <c>r</c> is <c>256 + 4 r + (s − 5)</c>; object <c>i</c> of the files is record <c>256 + i</c>.
    /// Began as a port of <c>Tools/BuildingStyles/gen_bank.py</c>; since 0.1.2 this is the recipe and the scripts are its first version.
    /// </summary>
    public static class BuildingStyleConverter
    {
        private const int Bank = 2;
        private const int Tribes = 4;
        private const int FirstStyle = 5;

        // The first tribe's record and the distance to the next tribe's.
        private static readonly (StyledBuilding Kind, int Record, int Step)[] Buildings =
        {
            (StyledBuilding.Hut, 107, 3), (StyledBuilding.Hut, 108, 3), (StyledBuilding.Hut, 109, 3),
            (StyledBuilding.Hut, 119, 3), (StyledBuilding.Hut, 120, 3), (StyledBuilding.Hut, 121, 3),
            (StyledBuilding.Hut, 131, 3), (StyledBuilding.Hut, 132, 3), (StyledBuilding.Hut, 133, 3),
            (StyledBuilding.Tower, 79, 1), (StyledBuilding.Temple, 95, 1), (StyledBuilding.SpyHut, 91, 1), (StyledBuilding.Other, 103, 1),
            (StyledBuilding.Other, 99, 1), (StyledBuilding.Other, 83, 1), (StyledBuilding.Other, 87, 1),
        };

        /// <summary>Makes the bank from a copy's <c>objects/OBJS0-2</c>, <c>FACS0-2</c> and <c>PNTS0-2</c>.</summary>
        /// <exception cref="OriginalFileMissingException">One of them is missing.</exception>
        /// <exception cref="OriginalFormatException">One of them is damaged.</exception>
        public static StyleBankFiles Convert(IOriginalFiles files)
        {
            string suffix = "0-" + Bank.ToString(CultureInfo.InvariantCulture) + ".DAT";
            return Convert(files.Read("objects/OBJS" + suffix), files.Read("objects/FACS" + suffix), files.Read("objects/PNTS" + suffix));
        }

        /// <summary>Makes the bank from the bytes of bank 2.</summary>
        /// <exception cref="OriginalFormatException">A record points outside its file.</exception>
        public static StyleBankFiles Convert(byte[] objs, byte[] facs, byte[] pnts)
        {
            var output = new StyleBankWriter();
            var records = new Dictionary<int, StyleRecord>();
            foreach (BuildingStyle style in BuildingStyle.All)
            {
                foreach ((StyledBuilding kind, int record, int step) in Buildings)
                {
                    var tribes = new StyleRecord[Tribes];
                    for (int tribe = 0; tribe < Tribes; tribe++)
                    {
                        tribes[tribe] = Read(record + (step * tribe));
                    }

                    int index = (4 * record) + style.Number - FirstStyle;
                    if (kind == StyledBuilding.SpyHut)
                    {
                        AddSpyHut(output, index, SpyHuts.Of(style.Number), tribes[Tribes - 1]);
                    }
                    else
                    {
                        StyleRecord source = tribes[kind == StyledBuilding.Tower ? style.TowerLayer : Tribes - 1];
                        output.Add(index, source.Header, PointsOf(style, kind, source, tribes), FacesOf(style, source, tribes));
                    }
                }
            }

            return output.ToFiles();

            StyleRecord Read(int number)
            {
                if (records.TryGetValue(number, out StyleRecord known))
                {
                    return known;
                }

                try
                {
                    return records[number] = new StyleRecord(objs, facs, pnts, number);
                }
                catch (Exception e) when (e is ArgumentOutOfRangeException || e is OverflowException)
                {
                    throw new OriginalFormatException("object bank 2", number * StyleRecord.HeaderSize, "record " + number + " points outside the files");
                }
            }
        }

        private static double[] PointsOf(BuildingStyle style, StyledBuilding kind, StyleRecord source, StyleRecord[] tribes)
        {
            bool tower = kind == StyledBuilding.Tower;
            Func<int, bool> isProtected = tower ? StyleTiles.IsTowerDetail : (Func<int, bool>)null;
            double[] at = tower || kind == StyledBuilding.Temple ? source.Points : MeanOf(source, tribes);
            if (kind == StyledBuilding.Temple && style.Temple != null)
            {
                return StyleShaper.Temple(at, source.Faces, style.Temple);
            }

            RoofShape roof = kind == StyledBuilding.Hut ? style.HutRoof : style.Roof;
            if (kind != StyledBuilding.Hut)
            {
                roof.Twist = 0.0;
            }

            if (tower)
            {
                roof.Drop = 0.0;
                roof.Flare = Math.Min(roof.Flare, 0.12);
                roof.Height = Math.Max(1.0, Math.Min(roof.Height, 1.1));
                roof.Bell = Math.Min(Math.Abs(roof.Bell), 0.2);
            }

            double[] bent = StyleShaper.Reshape(at, source.Faces, roof, isProtected);
            List<RoofPart> parts = RoofPart.Find(at, source.Faces);
            if (style.Edit != null && !tower && parts.Count > 0)
            {
                bent = StyleShaper.EditParts(at, source.Faces, bent, parts, style.Edit);
            }

            if (style.Rings == null || kind == StyledBuilding.Temple)
            {
                return bent;
            }

            // The guard sits in the basket under the tower's eaves: they stay where the original's are.
            RingShape rings = tower ? style.Rings.WithEaves(1.0, 0.0) : style.Rings;
            return StyleShaper.Rings(at, source.Faces, bent, parts, rings, isProtected);
        }

        // The mean of the four tribes' buildings in the source's units, when they are the same mesh (else the source's points).
        private static double[] MeanOf(StyleRecord source, StyleRecord[] tribes)
        {
            foreach (StyleRecord tribe in tribes)
            {
                if (tribe.Points.Length != source.Points.Length || !StyleFace.SamePoints(tribe.Faces, source.Faces))
                {
                    return source.Points;
                }
            }

            var mean = new double[source.Points.Length];
            for (int i = 0; i < mean.Length; i++)
            {
                double sum = 0;
                foreach (StyleRecord tribe in tribes)
                {
                    sum += tribe.Points[i] * tribe.Scale;
                }

                mean[i] = sum / (Tribes * (double)source.Scale);
            }

            return mean;
        }

        // The source's faces: thatch becomes the style's own tile and the tribe colours the first tribe's.
        private static List<byte[]> FacesOf(BuildingStyle style, StyleRecord source, StyleRecord[] tribes)
        {
            bool sameMesh = Array.TrueForAll(tribes, tribe => StyleFace.SamePoints(tribe.Faces, source.Faces));
            var faces = new List<byte[]>(source.Faces.Length);
            for (int i = 0; i < source.Faces.Length; i++)
            {
                StyleFace face = source.Faces[i];
                var raw = (byte[])face.Raw.Clone();
                if (!face.IsColour && face.Tile >= 0)
                {
                    int tile = StyleTiles.IsRoof(face.Tile) ? StyleTiles.NewRoof + style.Number - FirstStyle
                        : sameMesh ? tribes[0].Faces[i].Tile
                        : StyleTiles.OfFirstTribe(face.Tile);
                    BinaryPrimitives.WriteInt16LittleEndian(raw.AsSpan(StyleFace.TileOffset), (short)tile);
                }

                faces.Add(raw);
            }

            return faces;
        }

        // A hut of ours at the source's scale; its faces start from a keyed quad of the source.
        private static void AddSpyHut(StyleBankWriter output, int index, HutModel hut, StyleRecord source)
        {
            StyleFace template = Array.Find(source.Faces, face => face.Mode == 7 && face.Raw[6] == 4)
                ?? throw new OriginalFormatException("object bank 2", 0, "the spy hut has no keyed quad");
            double unitsPerCell = 65536.0 / source.Scale;
            var points = new double[hut.Points.Count * 3];
            double top = 1e-6;
            for (int i = 0; i < hut.Points.Count; i++)
            {
                points[i * 3] = hut.Points[i].X * unitsPerCell;
                points[(i * 3) + 1] = hut.Points[i].Y * unitsPerCell;
                points[(i * 3) + 2] = hut.Points[i].Z * unitsPerCell;
                top = Math.Max(top, hut.Points[i].Y);
            }

            var faces = new List<byte[]>(hut.Faces.Count);
            foreach (HutFace face in hut.Faces)
            {
                faces.Add(RecordOf(face, hut, template.Raw, top));
            }

            output.Add(index, source.Header, points, faces);
        }

        private static byte[] RecordOf(HutFace face, HutModel hut, byte[] template, double top)
        {
            var raw = (byte[])template.Clone();
            BinaryPrimitives.WriteInt16LittleEndian(raw.AsSpan(StyleFace.TileOffset), (short)StyleTiles.OfFirstTribe(face.Tile));
            raw[6] = (byte)face.Points.Length;
            raw[7] = face.Mode;
            double height = 0;
            for (int c = 0; c < 4; c++)
            {
                bool used = c < face.Points.Length;
                Span<byte> uv = raw.AsSpan(StyleFace.UvOffset + (c * 8));
                BinaryPrimitives.WriteInt32LittleEndian(uv, used ? (int)Math.Round(face.Uv[c].U * 65536) : 0);
                BinaryPrimitives.WriteInt32LittleEndian(uv.Slice(4), used ? (int)Math.Round(face.Uv[c].V * 65536) : 0);
                BinaryPrimitives.WriteInt16LittleEndian(raw.AsSpan(StyleFace.PointsOffset + (c * 2)), (short)(used ? face.Points[c] : 0));
                height += used ? hut.Points[face.Points[c]].Y : 0;
            }

            height = height / face.Points.Length / top;
            raw[58] = 0; // no depth bias
            raw[59] = (byte)(height < 0.35 ? 0xFF : height < 0.7 ? 0xEE : 0xCC); // building stages that show it: the low faces first
            return raw;
        }
    }
}
