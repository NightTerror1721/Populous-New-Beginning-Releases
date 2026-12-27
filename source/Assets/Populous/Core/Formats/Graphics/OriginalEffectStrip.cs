using System.Collections.Generic;

namespace Populous.Formats.Graphics
{
    /// <summary>
    /// One animated effect sprite of the original: consecutive sprites of <c>hfx0-0.dat</c> from <see cref="FirstSprite"/>, the
    /// draw-table row the effect's init sets (in the original: frames, byte 7 the tint variant) and the variant the effect's
    /// init may set after it.
    /// </summary>
    public readonly struct OriginalEffectStrip
    {
        /// <summary>A strip.</summary>
        public OriginalEffectStrip(string id, int drawRow, int firstSprite, int frames, int variant, bool loops, bool ghost = false, int anchor = 32,
            int spriteStep = 1, bool mask = false)
        {
            SpriteStep = spriteStep;
            Mask = mask;
            Id = id;
            DrawRow = drawRow;
            FirstSprite = firstSprite;
            Frames = frames;
            Variant = variant;
            Loops = loops;
            Ghost = ghost;
            Anchor = anchor;
        }

        /// <summary>Our name of the strip.</summary>
        public string Id { get; }

        /// <summary>Row of the original draw table.</summary>
        public int DrawRow { get; }

        /// <summary>First sprite index in <c>hfx0-0.dat</c>.</summary>
        public int FirstSprite { get; }

        /// <summary>Frames (consecutive sprites).</summary>
        public int Frames { get; }

        /// <summary>The thing's tint variant: below −15 plain palette colours, −15 … 15 a tint table (15 = 0).</summary>
        public int Variant { get; }

        /// <summary>True when the strip loops; false = plays once and then shows nothing.</summary>
        public bool Loops { get; }

        /// <summary>True when the draw row sets the ghost flag (0x4000): drawn at a third of full strength.</summary>
        public bool Ghost { get; }

        /// <summary>How much of the sprite's height stands above its point, in 32ths (32 = bottom on the point; splash 20).</summary>
        public int Anchor { get; }

        /// <summary>Sprite index step between frames (frame f = <see cref="FirstSprite"/> + f · step; the circles step −2).</summary>
        public int SpriteStep { get; }

        /// <summary>True when the frames are one-colour masks (<see cref="EffectSpriteBlend.Mask"/>).</summary>
        public bool Mask { get; }

        /// <summary>The sprite of frame <paramref name="frame"/>.</summary>
        public int SpriteOf(int frame) => FirstSprite + (frame * SpriteStep);

        /// <summary>How the pixels are decoded.</summary>
        public EffectSpriteBlend Blend => Mask ? EffectSpriteBlend.Mask :
            Variant < OriginalEffectSprites.FirstTintVariant ? (Ghost ? EffectSpriteBlend.Ghost : EffectSpriteBlend.Opaque) : EffectSpriteBlend.Tinted;
    }
}
