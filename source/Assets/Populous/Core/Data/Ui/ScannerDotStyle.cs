using System;
using System.Collections.Generic;

namespace Populous.Data.Ui
{
    /// <summary>The look of one dot kind, in pixels of the scanner texture.</summary>
    public sealed class ScannerDotStyle
    {
        /// <summary>A style.</summary>
        public ScannerDotStyle(ScannerDotKind kind, int size, ScannerColour colour, bool round = false, int outline = 0,
            ScannerColour outlineColour = default)
        {
            Kind = kind;
            Size = size;
            Colour = colour;
            Round = round;
            Outline = outline;
            OutlineColour = outlineColour;
        }

        /// <summary>The kind.</summary>
        public ScannerDotKind Kind { get; }

        /// <summary>Side of the stamp, texture pixels (1 … 31).</summary>
        public int Size { get; }

        /// <summary>Fill colour.</summary>
        public ScannerColour Colour { get; }

        /// <summary>A disc instead of a square.</summary>
        public bool Round { get; }

        /// <summary>Width of the ring around it (0 = none).</summary>
        public int Outline { get; }

        /// <summary>Colour of the ring.</summary>
        public ScannerColour OutlineColour { get; }
    }
}
