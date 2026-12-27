using System.Collections.Generic;

namespace Populous.Formats.Graphics
{
    /// <summary>
    /// How the 1.5's hardware renderer turns an effect sprite's pixels into colours. Every kind is drawn with ordinary alpha
    /// blending (source alpha, one minus source alpha): the 1.5 draws no effect sprite additively.
    /// </summary>
    public enum EffectSpriteBlend : byte
    {
        /// <summary>Palette colours, opaque, index 0 clear (variant below −15).</summary>
        Opaque = 0,

        /// <summary>Palette colours at a third of full strength (lightning; vertex colour 0x55ffffff).</summary>
        Ghost = 1,

        /// <summary>Colour block and strength per pixel through the tint table of the strip's variant (variant −15 … 15).</summary>
        Tinted = 2,

        /// <summary>Every pixel of the sprite's runs in one colour, opaque (the sprite circles: palette 130, white).</summary>
        Mask = 3,
    }
}
