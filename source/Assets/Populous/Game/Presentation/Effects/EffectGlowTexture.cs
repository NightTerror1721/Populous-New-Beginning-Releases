using UnityEngine;

namespace Populous.Presentation.Effects
{
    /// <summary>
    /// The 1.5's lightning glow: a 32 × 32 A8R8G8B8 texture, texel (x, y) of value v = min(255, t(x) · t(y)) with t = 0 … 15 …
    /// 0, coloured R = G = A = v, B = 0xC0 + v / 4: white at the middle, blue towards the edges. Strands and sparks are quads
    /// that read it across their width from u 0.2 to 0.8 at v 0.5; this is that row, pre-sampled so a quad's 0 … 1 across
    /// covers it.
    /// </summary>
    public static class EffectGlowTexture
    {
        /// <summary>Side of the original texture.</summary>
        public const int Side = 32;

        /// <summary>First and last u the strands read (0.2 and 0.8).</summary>
        public const float FirstU = 0.2f, LastU = 0.8f;

        /// <summary>The colour of texel <paramref name="x"/> of row <paramref name="y"/> of the original texture.</summary>
        public static Color32 Texel(int x, int y)
        {
            int v = Mathf.Min(255, Ramp(x) * Ramp(y));
            return new Color32((byte)v, (byte)v, (byte)((v >> 2) + 0xC0), (byte)v);
        }

        /// <summary>The row the strands read, bilinearly sampled over u 0.2 … 0.8 into <see cref="Side"/> texels.</summary>
        public static Texture2D CreateStrip()
        {
            var texture = new Texture2D(Side, 1, TextureFormat.RGBA32, false, false)
            {
                name = "Effects glow", hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
            };

            var row = new Color32[Side];
            for (int j = 0; j < Side; j++)
            {
                float u = FirstU + ((LastU - FirstU) * (j + 0.5f) / Side);
                float x = (u * Side) - 0.5f;
                int x0 = Mathf.Clamp(Mathf.FloorToInt(x), 0, Side - 1);
                int x1 = Mathf.Min(x0 + 1, Side - 1);
                row[j] = Color32.Lerp(Texel(x0, Side / 2), Texel(x1, Side / 2), x - Mathf.Floor(x));
            }

            texture.SetPixels32(row);
            texture.Apply(false, false);
            return texture;
        }

        /// <summary>
        /// The strip as <see cref="CreateStrip"/> shows it bilinear-filtered, sampled <paramref name="texels"/> times across and
        /// point-filtered (2 rows): the effects' atlas keeps one sampler, so the bolts' glow goes in already smoothed.
        /// </summary>
        public static Texture2D CreateFineStrip(int texels)
        {
            Texture2D coarse = CreateStrip();
            Color32[] row = coarse.GetPixels32();
            Object.DestroyImmediate(coarse);
            var texture = new Texture2D(texels, 2, TextureFormat.RGBA32, false, false)
            {
                name = "Effects glow (fine)", hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point,
            };

            var pixels = new Color32[texels * 2];
            for (int j = 0; j < texels; j++)
            {
                float x = ((j + 0.5f) * Side / texels) - 0.5f;
                int x0 = Mathf.Clamp(Mathf.FloorToInt(x), 0, Side - 1);
                int x1 = Mathf.Clamp(x0 + 1, 0, Side - 1);
                Color32 texel = Color32.Lerp(row[x0], row[x1], Mathf.Clamp01(x - Mathf.Floor(x)));
                pixels[j] = texel;
                pixels[j + texels] = texel;
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }

        private static int Ramp(int i) => i < 16 ? i : 31 - i;
    }
}
