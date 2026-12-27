using System;
using System.Collections.Generic;

namespace Populous.Data.Ui
{
    /// <summary>A colour rule: <c>"#rrggbb"</c>, <c>"pal:191"</c> or <c>"tribe:1"</c>.</summary>
    public readonly struct ScannerColour : IEquatable<ScannerColour>
    {
        /// <summary>A rule.</summary>
        public ScannerColour(ScannerColourKind kind, int value)
        {
            Kind = kind;
            Value = value;
        }

        /// <summary>The rule's kind.</summary>
        public ScannerColourKind Kind { get; }

        /// <summary>0xRRGGBB, a palette index or a tribe colour slot.</summary>
        public int Value { get; }

        /// <summary>A fixed colour.</summary>
        public static ScannerColour Rgb(int rgb) => new ScannerColour(ScannerColourKind.Rgb, rgb & 0xFFFFFF);

        /// <summary>A palette index.</summary>
        public static ScannerColour Palette(int index) => new ScannerColour(ScannerColourKind.Palette, index & 0xFF);

        /// <summary>A tribe colour slot.</summary>
        public static ScannerColour Tribe(int slot) => new ScannerColour(ScannerColourKind.Tribe, slot);

        /// <inheritdoc/>
        public bool Equals(ScannerColour other) => Kind == other.Kind && Value == other.Value;

        /// <inheritdoc/>
        public override bool Equals(object obj) => obj is ScannerColour other && Equals(other);

        /// <inheritdoc/>
        public override int GetHashCode() => ((int)Kind << 24) ^ Value;

        /// <inheritdoc/>
        public override string ToString() =>
            Kind == ScannerColourKind.Rgb ? "#" + Value.ToString("x6") : Kind == ScannerColourKind.Palette ? "pal:" + Value : "tribe:" + Value;
    }
}
