using System;
using System.Collections.Generic;
using Populous.Data.Appearance;
using Populous.Data.Saving;
using UnityEngine;

namespace Populous.UI.Menus.Screens
{
    /// <summary>
    /// The pictures of a save in the Load and Save screens (plan F17.3 L1, L2, L7): its minimap or its screenshot (the
    /// toggle), and the population of every tribe over the match drawn in the tribes' colours (a wide graph under it).
    /// </summary>
    public sealed class SavePicture : IDisposable
    {
        /// <summary>Width of the population graph, px.</summary>
        public const int GraphWidth = 460;

        /// <summary>Height of the population graph, px.</summary>
        public const int GraphHeight = 150;

        private static readonly Color32 Background = new Color32(14, 10, 5, 255);
        private static readonly Color32 Grid = new Color32(60, 46, 28, 255);

        private Texture2D _picture;
        private Texture2D _graph;
        private SaveHeader _header;
        private Show _built = (Show)255;

        /// <summary>What the picture shows.</summary>
        public enum Show : byte
        {
            /// <summary>The minimap at save time.</summary>
            Minimap = 0,

            /// <summary>The game view at save time.</summary>
            Screenshot = 1,
        }

        /// <summary>What it shows (the toggle).</summary>
        public Show Kind { get; set; }

        /// <summary>The minimap or the screenshot, or null.</summary>
        public Texture Picture => _picture;

        /// <summary>The population graph, or null.</summary>
        public Texture Graph => _graph;

        /// <summary>Grows when a picture changes.</summary>
        public int Version { get; private set; }

        /// <summary>Shows <paramref name="header"/>'s pictures (null: none), the graph in <paramref name="colours"/>.</summary>
        public void Set(SaveHeader header, TribeColours colours)
        {
            if (ReferenceEquals(header, _header) && _built == Kind)
            {
                return;
            }

            bool same = ReferenceEquals(header, _header);
            _header = header;
            _built = Kind;
            Destroy(ref _picture);
            if (!same)
            {
                Destroy(ref _graph);
                _graph = header != null ? BuildGraph(header, colours) : null;
            }

            if (header != null)
            {
                _picture = Decode(Kind == Show.Screenshot ? header.Screenshot : header.Minimap);
            }

            Version++;
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            Destroy(ref _picture);
            Destroy(ref _graph);
            _header = null;
        }

        private static void Destroy(ref Texture2D texture)
        {
            if (texture != null)
            {
                Free(texture);
                texture = null;
            }
        }

        private static void Free(Texture2D texture)
        {
            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(texture);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }

        /// <summary>A PNG / JPG from a header as a texture (null: none or unreadable); the caller destroys it.</summary>
        public static Texture2D Decode(byte[] image)
        {
            if (image == null || image.Length == 0)
            {
                return null;
            }

            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            if (!texture.LoadImage(image, true))
            {
                Free(texture);
                return null;
            }

            return texture;
        }

        /// <summary>Destroys a texture made by <see cref="Decode"/>.</summary>
        public static void Release(Texture2D texture)
        {
            if (texture != null)
            {
                Free(texture);
            }
        }

        private static Texture2D BuildGraph(SaveHeader header, TribeColours colours)
        {
            var pixels = new Color32[GraphWidth * GraphHeight];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = Background;
            }

            for (int g = 1; g < 4; g++)
            {
                int y = g * GraphHeight / 4;
                for (int x = 0; x < GraphWidth; x++)
                {
                    pixels[(y * GraphWidth) + x] = Grid;
                }
            }

            int max = 1, points = 0;
            IReadOnlyList<int[]> samples = header.PopulationSamples;
            for (int t = 0; t < samples.Count; t++)
            {
                int[] s = samples[t];
                for (int i = 0; s != null && i < s.Length; i++)
                {
                    max = Math.Max(max, s[i]);
                }

                points = Math.Max(points, s?.Length ?? 0);
            }

            for (int t = 0; t < samples.Count && points > 1; t++)
            {
                int[] s = samples[t];
                Color32 colour = ColourOf(header, t, colours);
                for (int i = 1; s != null && i < s.Length; i++)
                {
                    Line(pixels, X(i - 1, points), Y(s[i - 1], max), X(i, points), Y(s[i], max), colour);
                }
            }

            var texture = new Texture2D(GraphWidth, GraphHeight, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private static int X(int i, int points) => 4 + (i * (GraphWidth - 9) / Math.Max(1, points - 1));

        // Texture rows go up: 0 people at the bottom.
        private static int Y(int value, int max) => 4 + (int)((long)value * (GraphHeight - 9) / max);

        private static Color32 ColourOf(SaveHeader header, int index, TribeColours colours)
        {
            string id = index < header.Tribes.Count ? header.Tribes[index].Colour : null;
            if (!string.IsNullOrEmpty(id) && colours != null && colours.TryGet(id, out TribeColourDefinition c))
            {
                uint rgb = c.UiRgb;
                return new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
            }

            return new Color32(0xdb, 0xb3, 0x3f, 255);
        }

        // A 2-px line (Bresenham, doubled vertically).
        private static void Line(Color32[] pixels, int x0, int y0, int x1, int y1, Color32 colour)
        {
            int dx = Math.Abs(x1 - x0), dy = -Math.Abs(y1 - y0);
            int sx = x0 < x1 ? 1 : -1, sy = y0 < y1 ? 1 : -1, err = dx + dy;
            while (true)
            {
                Plot(pixels, x0, y0, colour);
                Plot(pixels, x0, y0 + 1, colour);
                if (x0 == x1 && y0 == y1)
                {
                    break;
                }

                int e2 = 2 * err;
                if (e2 >= dy)
                {
                    err += dy;
                    x0 += sx;
                }

                if (e2 <= dx)
                {
                    err += dx;
                    y0 += sy;
                }
            }
        }

        private static void Plot(Color32[] pixels, int x, int y, Color32 colour)
        {
            if (x >= 0 && x < GraphWidth && y >= 0 && y < GraphHeight)
            {
                pixels[(y * GraphWidth) + x] = colour;
            }
        }
    }
}
