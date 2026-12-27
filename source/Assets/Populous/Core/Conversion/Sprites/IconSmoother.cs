using System;
using System.Collections.Generic;
using Populous.Formats.Graphics;

namespace Populous.Conversion.Sprites
{
    /// <summary>
    /// A smooth, larger redraw of a small palette sprite (the World View's icons): every colour's area is traced as a soft
    /// field (a Gaussian over the original pixels, read at <c>scale</c>× the resolution) and cut at its middle with an
    /// anti-aliased edge, so stair-stepped lines become clean strokes and corners round off, keeping the same shapes and
    /// colours. The result is <c>scale</c>× the sprite's size.
    /// </summary>
    public static class IconSmoother
    {
        // The field's spread over the original pixels: wide enough to join the steps of a diagonal, narrow enough to keep
        // one-pixel lines and gaps.
        private const float Sigma = 0.62f;
        private const int Reach = 2;

        /// <summary>The smoothed sprite.</summary>
        public static ImageData Smooth(OriginalSprite sprite, OriginalPalette palette, int scale)
        {
            int w = sprite.Width, h = sprite.Height;
            int ow = Math.Max(1, w * scale), oh = Math.Max(1, h * scale);

            // The sprite's colours and each pixel's colour slot (−1 clear).
            var colours = new List<byte>();
            var slot = new int[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if (!sprite.IsOpaque(x, y))
                    {
                        slot[(y * w) + x] = -1;
                        continue;
                    }

                    byte index = sprite.IndexAt(x, y);
                    int c = colours.IndexOf(index);
                    if (c < 0)
                    {
                        c = colours.Count;
                        colours.Add(index);
                    }

                    slot[(y * w) + x] = c;
                }
            }

            var rgba = new byte[ow * oh * 4];
            var field = new float[Math.Max(1, colours.Count)];
            float edge = 0.5f / (scale * Sigma * 1.2f); // about one output pixel of anti-aliasing
            for (int oy = 0; oy < oh; oy++)
            {
                // Source coordinates of the output pixel's centre (y down in the sprite).
                float sy = ((oy + 0.5f) / scale) - 0.5f;
                for (int ox = 0; ox < ow; ox++)
                {
                    float sx = ((ox + 0.5f) / scale) - 0.5f;
                    Array.Clear(field, 0, field.Length);
                    float total = 0f, cover = 0f;
                    int cx = (int)Math.Round(sx), cy = (int)Math.Round(sy);
                    for (int y = cy - Reach; y <= cy + Reach; y++)
                    {
                        for (int x = cx - Reach; x <= cx + Reach; x++)
                        {
                            float dx = x - sx, dy = y - sy;
                            float g = (float)Math.Exp((double)(float)(-((dx * dx) + (dy * dy)) / (2f * Sigma * Sigma)));
                            total += g;
                            if (x < 0 || y < 0 || x >= w || y >= h)
                            {
                                continue;
                            }

                            int c = slot[(y * w) + x];
                            if (c >= 0)
                            {
                                field[c] += g;
                                cover += g;
                            }
                        }
                    }

                    cover /= Math.Max(total, 1e-6f);
                    float alpha = Step(0.5f - edge, 0.5f + edge, cover);
                    int o = (((oh - 1 - oy) * ow) + ox) * 4; // bottom-up
                    if (alpha <= 0f || colours.Count == 0)
                    {
                        continue;
                    }

                    // The colour: the strongest fields, blended only across a thin seam between two colours.
                    float r = 0f, gch = 0f, b = 0f, weights = 0f;
                    for (int c = 0; c < colours.Count; c++)
                    {
                        float f = field[c] / Math.Max(total, 1e-6f);
                        float k = f * f * f * f * f * f;
                        weights += k;
                        r += k * palette.R(colours[c]);
                        gch += k * palette.G(colours[c]);
                        b += k * palette.B(colours[c]);
                    }

                    weights = Math.Max(weights, 1e-12f);
                    rgba[o] = ToByte((float)(r / weights));
                    rgba[o + 1] = ToByte((float)(gch / weights));
                    rgba[o + 2] = ToByte((float)(b / weights));
                    rgba[o + 3] = ToByte((float)(alpha * 255f));
                }
            }

            return new ImageData(ow, oh, rgba);
        }

        // The casts to float cut a value to 32 bits, which Mono may keep wider: the same picture on every runtime.
        private static byte ToByte(float value) => (byte)Math.Max(0, Math.Min(255, (int)Math.Round((double)(float)value)));

        private static float Step(float a, float b, float x)
        {
            float t = Math.Max(0f, Math.Min(1f, (x - a) / (b - a)));
            return t * t * (3f - (2f * t));
        }
    }
}
