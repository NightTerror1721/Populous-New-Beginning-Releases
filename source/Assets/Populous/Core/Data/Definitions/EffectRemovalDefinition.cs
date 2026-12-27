using System;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// How the owner of an effect may remove it (the swamp, the original net action 0x78): the first own live effect of the
    /// definition whose cell is within <see cref="RangeCells"/> cells of the point the owner picked ends, and <see cref="Cue"/>
    /// plays at its cell centre. Read by the generic owner-removal command.
    /// </summary>
    public sealed class EffectRemovalDefinition : IEquatable<EffectRemovalDefinition>
    {
        /// <summary>A removal rule.</summary>
        /// <exception cref="ArgumentException">A negative range.</exception>
        public EffectRemovalDefinition(int rangeCells, string cue = null)
        {
            if (rangeCells < 0)
            {
                throw new ArgumentException("an owner removal's range cannot be negative", nameof(rangeCells));
            }

            RangeCells = rangeCells;
            Cue = string.IsNullOrEmpty(cue) ? null : cue;
        }

        /// <summary>Cells (on each axis, across the map edge) between the picked cell and the effect's cell (1: the 3 × 3 around it).</summary>
        public int RangeCells { get; }

        /// <summary>The cue played at the removed effect's cell centre, or null.</summary>
        public string Cue { get; }

        /// <inheritdoc />
        public bool Equals(EffectRemovalDefinition other) => other != null && RangeCells == other.RangeCells && Cue == other.Cue;

        /// <inheritdoc />
        public override bool Equals(object obj) => Equals(obj as EffectRemovalDefinition);

        /// <inheritdoc />
        public override int GetHashCode() => RangeCells;
    }
}
