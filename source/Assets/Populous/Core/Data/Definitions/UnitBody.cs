using System;
using System.Collections.Generic;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// Imported from the campaign bank; banks 0 and 2 … 7 agree.
    /// </summary>
    public sealed class UnitBody : IEquatable<UnitBody>
    {
        private readonly int[] _hold;
        private readonly BuildingFaceSet[] _faces;

        /// <summary>A body: <paramref name="hold"/> = x, y, z per pose; <paramref name="faces"/> per pose (entries may be null).</summary>
        /// <exception cref="ArgumentException">No pose, a hold point list of another length, or a scale not above 0.</exception>
        public UnitBody(int scale, IReadOnlyList<int> hold, IReadOnlyList<BuildingFaceSet> faces)
        {
            if (scale <= 0)
            {
                throw new ArgumentException("a body's scale must be above 0, got " + scale);
            }

            if (hold == null || hold.Count == 0 || hold.Count % 3 != 0)
            {
                throw new ArgumentException("a body's hold points are x, y, z per pose");
            }

            int poses = hold.Count / 3;
            if (faces != null && faces.Count != poses)
            {
                throw new ArgumentException("a body has " + poses + " poses but " + faces.Count + " face sets");
            }

            Scale = scale;
            _hold = new int[hold.Count];
            for (int i = 0; i < _hold.Length; i++)
            {
                _hold[i] = hold[i];
            }

            _faces = new BuildingFaceSet[poses];
            for (int p = 0; p < poses && faces != null; p++)
            {
                _faces[p] = faces[p];
            }
        }

        /// <summary>The object's own size in 1/256.</summary>
        public int Scale { get; }

        /// <summary>Poses (0 flying, 1 diving).</summary>
        public int PoseCount => _hold.Length / 3;

        /// <summary>The hand point of pose <paramref name="pose"/>, model units (x across, y up, z ahead).</summary>
        public int HoldX(int pose) => _hold[Clamp(pose) * 3];

        /// <inheritdoc cref="HoldX"/>
        public int HoldY(int pose) => _hold[(Clamp(pose) * 3) + 1];

        /// <inheritdoc cref="HoldX"/>
        public int HoldZ(int pose) => _hold[(Clamp(pose) * 3) + 2];

        /// <summary>The faces of pose <paramref name="pose"/> (null: none).</summary>
        public BuildingFaceSet Faces(int pose) => _faces[Clamp(pose)];

        /// <summary>The hold points, x, y, z per pose (for the serializer).</summary>
        public IReadOnlyList<int> HoldPoints => _hold;

        /// <inheritdoc />
        public bool Equals(UnitBody other)
        {
            if (other == null || other.Scale != Scale || other._hold.Length != _hold.Length)
            {
                return false;
            }

            for (int i = 0; i < _hold.Length; i++)
            {
                if (_hold[i] != other._hold[i])
                {
                    return false;
                }
            }

            for (int p = 0; p < _faces.Length; p++)
            {
                if (!Equals(_faces[p], other._faces[p]))
                {
                    return false;
                }
            }

            return true;
        }

        /// <inheritdoc />
        public override bool Equals(object obj) => Equals(obj as UnitBody);

        /// <inheritdoc />
        public override int GetHashCode() => (Scale * 31) + _hold.Length;

        private int Clamp(int pose) => pose < 0 ? 0 : pose >= PoseCount ? PoseCount - 1 : pose;
    }
}
