using System;
using System.Collections.Generic;

namespace Populous.Formats.Models
{
    /// <summary>The objects, faces and points of one bank (<c>objects/OBJS0-k</c>, <c>FACS0-k</c>, <c>PNTS0-k</c>).</summary>
    public sealed class OriginalModelBank
    {
        private readonly OriginalModel[] _objects;
        private readonly OriginalModelFace[] _faces;
        private readonly OriginalModelPoint[] _points;

        public OriginalModelBank(int bank, IReadOnlyList<OriginalModel> objects, IReadOnlyList<OriginalModelFace> faces,
            IReadOnlyList<OriginalModelPoint> points)
        {
            Bank = bank;
            _objects = Copy(objects);
            _faces = Copy(faces);
            _points = Copy(points);
        }

        /// <summary>The k of the file names.</summary>
        public int Bank { get; }

        /// <summary>Records in the bank (empty slots included).</summary>
        public int Count => _objects.Length;

        /// <summary>A record by its number (the object numbers of the type tables index here).</summary>
        public OriginalModel this[int number] => _objects[number];

        /// <summary>A face of an object.</summary>
        public OriginalModelFace FaceOf(in OriginalModel item, int face) => _faces[item.FirstFace + face];

        /// <summary>A point of an object.</summary>
        public OriginalModelPoint PointOf(in OriginalModel item, int point) => _points[item.FirstPoint + point];

        /// <summary>Faces in the bank (every object's).</summary>
        public int FaceTotal => _faces.Length;

        /// <summary>Points in the bank (every object's).</summary>
        public int PointTotal => _points.Length;

        /// <summary>A face by its index in the bank.</summary>
        public OriginalModelFace FaceAt(int index) => _faces[index];

        /// <summary>A point by its index in the bank.</summary>
        public OriginalModelPoint PointAt(int index) => _points[index];

        private static T[] Copy<T>(IReadOnlyList<T> items)
        {
            if (items == null)
            {
                throw new ArgumentNullException(nameof(items));
            }

            var copy = new T[items.Count];
            for (int i = 0; i < copy.Length; i++)
            {
                copy[i] = items[i];
            }

            return copy;
        }
    }
}
