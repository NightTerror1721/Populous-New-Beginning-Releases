namespace Populous.Formats.Animations
{
    /// <summary>
    /// One element of a frame (<c>VELE-0.ANI</c>): a sprite drawn at an offset from the foot point, with flags that say when it
    /// is drawn (kind, tag), whether it is flipped and whether it is a shadow.
    /// </summary>
    public readonly struct OriginalFrameElement
    {
        /// <summary>The file stores the sprite as (index + 1) × 6.</summary>
        public const int SpriteValueScale = 6;

        internal OriginalFrameElement(int spriteValue, int offsetX, int offsetY, int flags, int next)
        {
            Sprite = (spriteValue / SpriteValueScale) - 1;
            OffsetX = offsetX;
            OffsetY = offsetY;
            Flags = flags;
            Next = next;
        }

        /// <summary>Sprite index in the bank; −1 or past the bank for the empty elements of the patch (value 0xFFF8).</summary>
        public int Sprite { get; }

        /// <summary>Left edge of the sprite from the foot point, in pixels (unflipped frame).</summary>
        public int OffsetX { get; }

        /// <summary>Top edge of the sprite from the foot point, in pixels.</summary>
        public int OffsetY { get; }

        /// <summary>The raw flags.</summary>
        public int Flags { get; }

        /// <summary>Next element of the frame; 0 ends the list.</summary>
        public int Next { get; }

        /// <summary>0 = always drawn, 1 = tribe layer, 2 or more = variant group.</summary>
        public int Kind => (Flags & 0x1F0) >> 4;

        /// <summary>Tribe layer (kind 1) or variant version (kind ≥ 2).</summary>
        public int Tag => Flags >> 9;

        /// <summary>The sprite is drawn flipped left to right.</summary>
        public bool Mirrored => (Flags & 1) != 0;

        /// <summary>A shadow: kind 0 with 2 in the high byte (bit 0 of it aside). The game darkens what is under it.</summary>
        public bool IsShadow => Kind == 0 && ((Flags >> 8) & 0xFE) == 2;
    }
}
