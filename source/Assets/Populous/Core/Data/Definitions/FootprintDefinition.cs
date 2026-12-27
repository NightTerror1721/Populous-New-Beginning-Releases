using System;
using System.Collections.Generic;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// The cells a kind of building takes (plan F9, D1): one shape at heading 0, which the simulation turns for the
    /// other three headings, or four shapes when the original's four are not exact turns of the first (the spy hut and
    /// the boathouse; the rotation test says which).
    /// </summary>
    public sealed class FootprintDefinition : IEquatable<FootprintDefinition>
    {
        private readonly FootprintShape[] _shapes;

        /// <summary>A footprint with one shape (turned) or four (one per quarter turn).</summary>
        /// <exception cref="ArgumentException">Invalid id, not 1 or 4 shapes, or a single shape that cannot turn.</exception>
        public FootprintDefinition(string id, IReadOnlyList<FootprintShape> shapes)
        {
            Id = DefinitionId.Require(id, "footprint");
            if (shapes == null || (shapes.Count != 1 && shapes.Count != 4))
            {
                throw new ArgumentException("footprint \"" + id + "\": 1 or 4 shapes, got " + (shapes?.Count ?? 0));
            }

            _shapes = new FootprintShape[shapes.Count];
            for (int i = 0; i < _shapes.Length; i++)
            {
                _shapes[i] = shapes[i] ?? throw new ArgumentException("footprint \"" + id + "\": shape " + i + " is null");
            }

            if (_shapes.Length == 1)
            {
                // Fail at load, not when a match turns it: a level point on the first column cannot turn inside the grid.
                FootprintShape turned = _shapes[0];
                for (int q = 1; q < 4; q++)
                {
                    try
                    {
                        turned = FootprintRotation.Turn(turned);
                    }
                    catch (ArgumentException e)
                    {
                        throw new ArgumentException("footprint \"" + id + "\": " + e.Message, e);
                    }
                }
            }
        }

        /// <summary>Stable id ("hut").</summary>
        public string Id { get; }

        /// <summary>The shape at heading 0, then (when given) at 1, 2 and 3 quarter turns.</summary>
        public IReadOnlyList<FootprintShape> Shapes => _shapes;

        /// <summary>True when every heading has its own shape.</summary>
        public bool HasShapePerHeading => _shapes.Length == 4;

        /// <inheritdoc />
        public bool Equals(FootprintDefinition other)
        {
            if (other == null || Id != other.Id || _shapes.Length != other._shapes.Length)
            {
                return false;
            }

            for (int i = 0; i < _shapes.Length; i++)
            {
                if (!_shapes[i].Equals(other._shapes[i]))
                {
                    return false;
                }
            }

            return true;
        }

        /// <inheritdoc />
        public override bool Equals(object obj) => Equals(obj as FootprintDefinition);

        /// <inheritdoc />
        public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Id);

        /// <inheritdoc />
        public override string ToString() => "footprint " + Id;
    }
}
