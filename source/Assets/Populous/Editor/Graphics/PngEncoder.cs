using System;
using System.IO;
using Populous.Conversion;
using UnityEngine;

namespace Populous.Editor.Graphics
{
    /// <summary>Converted pictures to PNG bytes and back.</summary>
    internal static class PngEncoder
    {
        /// <summary>The PNG of <paramref name="image"/> (RGBA32, sRGB values as they are).</summary>
        public static byte[] Encode(ImageData image)
        {
            var texture = new Texture2D(image.Width, image.Height, TextureFormat.RGBA32, false, false);
            try
            {
                texture.LoadRawTextureData(image.Rgba);
                texture.Apply(false);
                return texture.EncodeToPNG();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }

        /// <summary>
        /// The bytes of the PNG at <paramref name="path"/> when it already shows <paramref name="image"/>, else its new PNG: a
        /// re-import leaves the file alone whatever encoder wrote it.
        /// </summary>
        public static byte[] EncodeOrKeep(string path, ImageData image)
        {
            if (File.Exists(path))
            {
                byte[] png = File.ReadAllBytes(path);
                ImageData shown = Decode(png);
                if (shown != null && shown.Width == image.Width && shown.Height == image.Height && shown.Rgba.AsSpan().SequenceEqual(image.Rgba))
                {
                    return png;
                }
            }

            return Encode(image);
        }

        /// <summary>The picture of a PNG, or null when it is not one.</summary>
        public static ImageData Decode(byte[] png)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
            try
            {
                if (!texture.LoadImage(png))
                {
                    return null;
                }

                Color32[] pixels = texture.GetPixels32();
                var rgba = new byte[pixels.Length * 4];
                for (int i = 0; i < pixels.Length; i++)
                {
                    rgba[i * 4] = pixels[i].r;
                    rgba[(i * 4) + 1] = pixels[i].g;
                    rgba[(i * 4) + 2] = pixels[i].b;
                    rgba[(i * 4) + 3] = pixels[i].a;
                }

                return new ImageData(texture.width, texture.height, rgba);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }
    }
}
