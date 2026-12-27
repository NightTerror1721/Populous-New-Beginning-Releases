using Unity.Burst;
using Unity.Collections;
using UnityEngine;

namespace Populous.UI.Scanner
{
    /// <summary>One dot of the scanner: its texture pixel, kind (<see cref="Populous.Data.Ui.ScannerDotKind"/>) and tribe column.</summary>
    public struct ScannerDot
    {
        /// <summary>Texture pixel, column.</summary>
        public short X;

        /// <summary>Texture pixel, row (= z).</summary>
        public short Y;

        /// <summary>The dot kind.</summary>
        public byte Kind;

        /// <summary>Tribe index, or <see cref="ScannerColours.NoTribe"/>.</summary>
        public byte Tribe;
    }
}
