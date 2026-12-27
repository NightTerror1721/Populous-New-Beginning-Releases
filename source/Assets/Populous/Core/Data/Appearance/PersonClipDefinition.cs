using System;
using Populous.Data.Definitions;

namespace Populous.Data.Appearance
{
    /// <summary>
    /// One clip of a look: its frames, pace, sheet and shade mask. The sheet has 8 rows (directions) of
    /// <see cref="FramesPerDirection"/> cells, drawn once for every tribe (plan F19.4.3): the tribe pixels are recoloured at
    /// draw time from the <see cref="Mask"/> (same size; null = nothing to recolour). <c>{design}</c> in both paths is
    /// replaced by a shaman design (1-8): the shaman look has one drawing per design.
    /// </summary>
    public sealed class PersonClipDefinition : IEquatable<PersonClipDefinition>
    {
        /// <summary>Directions of every clip (rows of its sheet).</summary>
        public const int Directions = 8;

        /// <summary>Largest cell side (the original's frames are 96 × 96).</summary>
        public const int MaxCellSide = 96;

        /// <summary>Marks where the shaman design (1-8) goes in a sheet or mask path.</summary>
        public const string DesignPlaceholder = "{design}";

        /// <summary>A clip.</summary>
        /// <exception cref="ArgumentException">Invalid name, counts, cell, pivot or sheet path.</exception>
        public PersonClipDefinition(string name, int framesPerDirection, int turnsPerFrame, bool loops,
            int cellWidth, int cellHeight, int pivotX, int pivotY, string sheet, string mask = null)
        {
            Name = DefinitionId.Require(name, "clip");
            if (framesPerDirection < 1 || framesPerDirection > 64)
            {
                throw new ArgumentException(name + ": framesPerDirection must be 1 … 64, got " + framesPerDirection);
            }

            if (turnsPerFrame < 1 || turnsPerFrame > 16)
            {
                throw new ArgumentException(name + ": turnsPerFrame must be 1 … 16, got " + turnsPerFrame);
            }

            if (cellWidth < 1 || cellWidth > MaxCellSide || cellHeight < 1 || cellHeight > MaxCellSide)
            {
                throw new ArgumentException(name + ": cell " + cellWidth + " × " + cellHeight + " is not inside "
                    + MaxCellSide + " × " + MaxCellSide);
            }

            if (pivotX < 0 || pivotX > cellWidth || pivotY < 0 || pivotY > cellHeight)
            {
                throw new ArgumentException(name + ": pivot (" + pivotX + ", " + pivotY + ") is outside the cell");
            }

            Sheet = CheckPath(sheet, name);
            Mask = mask == null ? null : CheckPath(mask, name);
            if (Mask != null && Mask.Contains(DesignPlaceholder) != Sheet.Contains(DesignPlaceholder))
            {
                throw new ArgumentException(name + ": the sheet and the mask must both have " + DesignPlaceholder + " or neither");
            }
            FramesPerDirection = framesPerDirection;
            TurnsPerFrame = turnsPerFrame;
            Loops = loops;
            CellWidth = cellWidth;
            CellHeight = cellHeight;
            PivotX = pivotX;
            PivotY = pivotY;
        }

        /// <summary>"stand", "walk", "work"… (an open set).</summary>
        public string Name { get; }

        /// <summary>Frames of each direction.</summary>
        public int FramesPerDirection { get; }

        /// <summary>Game turns each frame is shown (the original's pace).</summary>
        public int TurnsPerFrame { get; }

        /// <summary>False for clips played once.</summary>
        public bool Loops { get; }

        /// <summary>Cell width in pixels.</summary>
        public int CellWidth { get; }

        /// <summary>Cell height in pixels.</summary>
        public int CellHeight { get; }

        /// <summary>Foot point from the cell's left edge.</summary>
        public int PivotX { get; }

        /// <summary>Foot point from the cell's top edge.</summary>
        public int PivotY { get; }

        /// <summary>Path of the sheet, relative to the content root, with '/'.</summary>
        public string Sheet { get; }

        /// <summary>The shade mask (tribe pixels: <c>Populous.Formats.Graphics.TribeShadeMask</c> bytes), or null.</summary>
        public string Mask { get; }

        /// <summary>True when every shaman design has its own sheet.</summary>
        public bool IsPerDesign => Sheet.Contains(DesignPlaceholder);

        /// <summary>The sheet of a shaman design (1-8); the sheet itself when not per design.</summary>
        public string SheetFor(int design) => Expand(Sheet, design);

        /// <summary>The mask of a shaman design (1-8), or null.</summary>
        public string MaskFor(int design) => Mask == null ? null : Expand(Mask, design);

        private static string Expand(string path, int design) =>
            path.Replace(DesignPlaceholder, design.ToString(System.Globalization.CultureInfo.InvariantCulture));

        /// <inheritdoc />
        public bool Equals(PersonClipDefinition other) =>
            other != null && Name == other.Name && FramesPerDirection == other.FramesPerDirection
            && TurnsPerFrame == other.TurnsPerFrame && Loops == other.Loops && CellWidth == other.CellWidth
            && CellHeight == other.CellHeight && PivotX == other.PivotX && PivotY == other.PivotY && Sheet == other.Sheet && Mask == other.Mask;

        /// <inheritdoc />
        public override bool Equals(object obj) => Equals(obj as PersonClipDefinition);

        /// <inheritdoc />
        public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Name);

        internal static string CheckPath(string path, string owner)
        {
            if (string.IsNullOrWhiteSpace(path) || path.IndexOf('\\') >= 0 || path.StartsWith("/", StringComparison.Ordinal)
                || path.IndexOf(':') >= 0 || ("/" + path + "/").Contains("/../"))
            {
                throw new ArgumentException(owner + ": \"" + path + "\" is not a relative path with '/'");
            }

            return path;
        }
    }
}
