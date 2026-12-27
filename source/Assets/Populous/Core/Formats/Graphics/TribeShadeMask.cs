namespace Populous.Formats.Graphics
{
    /// <summary>
    /// Which palette indices of the original art are tribe shades, and the mask byte that marks them (plan F19.4.3). A mask
    /// byte is 0 for a pixel that is not a tribe shade, else <c>ramp · 8 + shade + 1</c>: the shade (0 dark … 7 light) is what
    /// the recolour uses, the ramp says which ramp the pixel was drawn with, so a neutral owner can still be drawn in the art's
    /// own colours. Ramps 0-3 are the original's (blue, red, yellow, green: HSPR0, BL320), 4-7 the 1.5's (cyan, pink, black,
    /// orange: HSPR1, used only for shamans 5-8).
    /// </summary>
    public static class TribeShadeMask
    {
        /// <summary>Shades in a ramp.</summary>
        public const int Shades = 8;

        /// <summary>Source ramps a mask can name: 4 original + 4 of the 1.5.</summary>
        public const int Ramps = 8;

        /// <summary>Ramps of the original's tribes 1-4 (layers 0-3).</summary>
        public const int OriginalRamps = 4;

        /// <summary>First palette index of the original ramps, by layer: blue, red, yellow, green.</summary>
        private static readonly int[] OriginalFirst = { 216, 240, 232, 224 };

        /// <summary>First palette index of the 1.5's ramps, by layer: cyan, pink, (black, irregular), orange.</summary>
        private static readonly int[] ModernFirst = { 140, 208, -1, 132 };

        /// <summary>The 1.5's black ramp: shades 0-3 are index 160 (pure black, shared), 4-7 indices 164-167.</summary>
        private const int BlackLight = 164;

        /// <summary>Shade 0 … 7 of <paramref name="index"/> on the original ramp of <paramref name="layer"/> (0-3), or −1.</summary>
        public static int ShadeOf(int index, int layer)
        {
            if ((uint)layer >= OriginalRamps)
            {
                return -1;
            }

            int shade = index - OriginalFirst[layer];
            return (uint)shade < Shades ? shade : -1;
        }

        /// <summary>Palette index of shade <paramref name="shade"/> (0-7) on the original ramp of <paramref name="layer"/> (0-3).</summary>
        public static int IndexOf(int layer, int shade) => OriginalFirst[layer] + shade;

        /// <summary>
        /// Shade of <paramref name="index"/> on any original ramp, and that ramp (0-3), or −1 (building atlases: every layer of
        /// BL320 is drawn with its own tribe's ramp, all in one texture).
        /// </summary>
        public static int ShadeOfAny(int index, out int ramp)
        {
            for (ramp = 0; ramp < OriginalRamps; ramp++)
            {
                int shade = ShadeOf(index, ramp);
                if (shade >= 0)
                {
                    return shade;
                }
            }

            ramp = -1;
            return -1;
        }

        /// <summary>
        /// Shade of <paramref name="index"/> on the 1.5's ramp of <paramref name="layer"/> (HSPR1, shamans 5-8), or −1. Index
        /// 160 (the black ramp's shades 0-3, pure black) is not masked: it cannot be told apart from black drawing (Q5).
        /// </summary>
        public static int ShadeOfModern(int index, int layer)
        {
            if ((uint)layer >= OriginalRamps)
            {
                return -1;
            }

            if (ModernFirst[layer] < 0)
            {
                int light = index - BlackLight;
                return (uint)light < 4 ? light + 4 : -1;
            }

            int shade = index - ModernFirst[layer];
            return (uint)shade < Shades ? shade : -1;
        }

        /// <summary>Mask byte of a shade on a ramp (0-7), or 0 for a shade below 0 (not a tribe pixel).</summary>
        public static byte Encode(int ramp, int shade) =>
            shade < 0 || (uint)ramp >= Ramps || shade >= Shades ? (byte)0 : (byte)((ramp * Shades) + shade + 1);

        /// <summary>Shade (0-7) of a mask byte, or −1 for 0.</summary>
        public static int ShadeOfByte(byte mask) => mask == 0 || mask > Ramps * Shades ? -1 : (mask - 1) % Shades;

        /// <summary>Ramp (0-7) of a mask byte, or −1 for 0.</summary>
        public static int RampOfByte(byte mask) => mask == 0 || mask > Ramps * Shades ? -1 : (mask - 1) / Shades;
    }
}
