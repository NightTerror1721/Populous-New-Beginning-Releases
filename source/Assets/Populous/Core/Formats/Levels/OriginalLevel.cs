using System;
using System.Collections.Generic;

namespace Populous.Formats.Levels
{
    /// <summary>Everything in a <c>levl*.dat</c>, decoded but not translated.</summary>
    public sealed class OriginalLevel
    {
        private readonly byte[] _cellLayerA;
        private readonly byte[] _cellLayerB;
        private readonly byte[] _noAccess;
        private readonly byte[] _sunlight;
        private readonly byte[] _tail;
        private readonly OriginalTribeRecord[] _tribeRecords;
        private readonly OriginalObject[] _objects;

        internal OriginalLevel(OriginalHeightMap heights, byte[] cellLayerA, byte[] cellLayerB, byte[] noAccess,
            OriginalTribeRecord[] tribeRecords, byte[] sunlight, OriginalObject[] objects, byte[] tail)
        {
            Heights = heights;
            _cellLayerA = cellLayerA;
            _cellLayerB = cellLayerB;
            _noAccess = noAccess;
            _tribeRecords = tribeRecords;
            _sunlight = sunlight;
            _objects = objects;
            _tail = tail ?? Array.Empty<byte>();
        }

        /// <summary>The 128 × 128 heights.</summary>
        public OriginalHeightMap Heights { get; }

        /// <summary>Cell layer A: an editor cache the game reads and discards.</summary>
        public ReadOnlySpan<byte> CellLayerA => _cellLayerA;

        /// <summary>Cell layer B: equal to A.</summary>
        public ReadOnlySpan<byte> CellLayerB => _cellLayerB;

        /// <summary>Cell layer C, one byte per cell (index z × 128 + x): non-zero = no unit may enter or build.</summary>
        public ReadOnlySpan<byte> NoAccess => _noAccess;

        /// <summary>The four tribe records (unused by the game).</summary>
        public IReadOnlyList<OriginalTribeRecord> TribeRecords => _tribeRecords;

        /// <summary>The three sunlight bytes (only the third one matters).</summary>
        public ReadOnlySpan<byte> Sunlight => _sunlight;

        /// <summary>Non-empty object records in file order.</summary>
        public IReadOnlyList<OriginalObject> Objects => _objects;

        /// <summary>The 150 reserved bytes of version 11 (empty for older versions).</summary>
        public ReadOnlySpan<byte> Tail => _tail;
    }
}
