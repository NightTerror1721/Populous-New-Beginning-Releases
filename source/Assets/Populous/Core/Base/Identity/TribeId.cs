using System;
using Populous.Core.Hashing;

namespace Populous.Core.Identity
{
    /// <summary>
    /// Who owns something (ARCHITECTURE §3.10). Raw 0 is <see cref="Neutral"/> (owned by nobody: trees, the vault, wild
    /// people), so <c>default(TribeId)</c> and zero-filled ownership data mean "nobody". Raw 1 … <see cref="MaxTribes"/> are
    /// the playable tribes, by colour (tribal) name: 1 Blue (Ikani), 2 Red (Dakini), 3 Yellow (Chumara), 4 Green (Matak), 5
    /// Cyan (Nuvari), 6 Magenta (Zuleka), 7 Orange (Tarumi), 8 Maroon (Koruk).
    /// </summary>
    /// <remarks>
    /// Per-tribe arrays are indexed with <see cref="Index"/> (raw − 1), so they have exactly <see cref="MaxTribes"/>
    /// entries and the neutral owner never takes a slot. Raising <see cref="MaxTribes"/> moves nothing else: Neutral stays 0.
    /// </remarks>
    public readonly struct TribeId : IEquatable<TribeId>, IStateHashable
    {
        /// <summary>Engine ceiling of playable tribes.</summary>
        public const int MaxTribes = 8;

        private readonly byte _raw;

        private TribeId(byte raw)
        {
            _raw = raw;
        }

        /// <summary>Owned by nobody: raw 0, the same as <c>default(TribeId)</c>.</summary>
        public static TribeId Neutral => default;

        /// <summary>A tribe from its raw value, 0 (Neutral) … <see cref="MaxTribes"/>.</summary>
        /// <exception cref="ArgumentOutOfRangeException">The value is above <see cref="MaxTribes"/>.</exception>
        public static TribeId FromRaw(int raw)
        {
            if (raw < 0 || raw > MaxTribes)
            {
                throw new ArgumentOutOfRangeException(nameof(raw), raw, "a tribe id is 0 (neutral) … " + MaxTribes);
            }

            return new TribeId((byte)raw);
        }

        /// <summary>A playable tribe from its array index, 0 … <see cref="MaxTribes"/> − 1 (raw = index + 1).</summary>
        /// <exception cref="ArgumentOutOfRangeException">The index is outside 0 … MaxTribes − 1.</exception>
        public static TribeId FromIndex(int index)
        {
            if (index < 0 || index >= MaxTribes)
            {
                throw new ArgumentOutOfRangeException(nameof(index), index, "a tribe index is 0 … " + (MaxTribes - 1));
            }

            return new TribeId((byte)(index + 1));
        }

        /// <summary>True for the neutral owner.</summary>
        public bool IsNeutral => _raw == 0;

        /// <summary>Raw value, 0 … <see cref="MaxTribes"/>.</summary>
        public byte Raw => _raw;

        /// <summary>Index into per-tribe arrays (raw − 1).</summary>
        /// <exception cref="InvalidOperationException">The id is <see cref="Neutral"/>, which has no tribe slot.</exception>
        public int Index => _raw != 0 ? _raw - 1 : throw new InvalidOperationException("the neutral owner has no tribe index");

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher) => hasher.Add((uint)_raw);

        /// <summary>Same tribe.</summary>
        public static bool operator ==(TribeId a, TribeId b) => a._raw == b._raw;

        /// <summary>Different tribes.</summary>
        public static bool operator !=(TribeId a, TribeId b) => a._raw != b._raw;

        /// <inheritdoc />
        public bool Equals(TribeId other) => _raw == other._raw;

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is TribeId other && _raw == other._raw;

        /// <inheritdoc />
        public override int GetHashCode() => _raw;

        /// <summary>"Neutral" or "Tribe n" (allocates).</summary>
        public override string ToString() => IsNeutral ? "Neutral" : "Tribe " + _raw;
    }
}
