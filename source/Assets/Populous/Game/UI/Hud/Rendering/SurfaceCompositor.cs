using System;
using Populous.UI.Common;
using UnityEngine;

namespace Populous.UI.Hud.Rendering
{
    /// <summary>
    /// Draws a <see cref="SurfaceRecipe"/> into a pixel buffer on the CPU (pure, testable): the steps in order, each clipped to
    /// its rectangle and to the surface, pieces alpha-blended over what is below. Rows of the buffer are bottom-up (as
    /// <see cref="Texture2D.SetPixels32(Color32[])"/> takes them). At scale <c>s</c> the buffer is s × the recipe's size and
    /// the pieces are expected at s texels per virtual pixel (<see cref="IPieceSource.Scale"/>).
    /// </summary>
    public static class SurfaceCompositor
    {
        /// <summary>Pieces of a 9-slice: TL, T, TR, L, C, R, BL, B, BR.</summary>
        public const int NinePieces = 9;

        /// <summary>Composes <paramref name="recipe"/> into <paramref name="target"/> (cleared first; length ≥ width · height · scale²).</summary>
        public static void Compose(SurfaceRecipe recipe, IPieceSource pieces, Color32[] target)
        {
            int s = Mathf.Max(1, pieces.Scale);
            int width = recipe.Width * s;
            int height = recipe.Height * s;
            Array.Clear(target, 0, width * height);
            var canvas = new PixelTarget(target, width, height);
            for (int i = 0; i < recipe.Ops.Count; i++)
            {
                SurfaceOp op = recipe.Ops[i];
                var clip = new RectInt(op.Rect.x * s, op.Rect.y * s, op.Rect.width * s, op.Rect.height * s);
                switch (op.Kind)
                {
                    case SurfaceOpKind.Fill:
                        canvas.Fill(clip, op.Colour);
                        break;
                    case SurfaceOpKind.Tile:
                        if (pieces.TryGet(op.Name, out PiecePixels tile))
                        {
                            canvas.Tile(tile, clip, clip.x, clip.y, clip.xMax, clip.yMax);
                        }

                        break;
                    case SurfaceOpKind.Piece:
                        if (pieces.TryGet(op.Name, out PiecePixels piece))
                        {
                            canvas.Draw(piece, clip.x, clip.y, clip);
                        }

                        break;
                    case SurfaceOpKind.Nine:
                        Nine(ref canvas, pieces, op.Name, clip);
                        break;
                }
            }
        }

        /// <summary>The piece name of slot <paramref name="k"/> (0 … 8) of the 9-slice <paramref name="prefix"/>.</summary>
        public static string NinePiece(string prefix, int k) => prefix + "-" + k;

        private static void Nine(ref PixelTarget canvas, IPieceSource pieces, string prefix, RectInt r)
        {
            var slots = new PiecePixels[NinePieces];
            Span<int> widths = stackalloc int[NinePieces];
            Span<int> heights = stackalloc int[NinePieces];
            for (int k = 0; k < NinePieces; k++)
            {
                pieces.TryGet(NinePiece(prefix, k), out slots[k]);
                widths[k] = W(slots[k]);
                heights[k] = H(slots[k]);
            }

            int smallest = int.MaxValue;
            for (int k = 0; k < NinePieces; k++)
            {
                if (widths[k] > 0)
                {
                    smallest = Math.Min(smallest, Math.Min(widths[k], heights[k]));
                }
            }

            if (smallest == int.MaxValue)
            {
                return;
            }

            var layout = new NineSlicePiece[NineSlice.MaxPieces(r.width, r.height, smallest)];
            int n = NineSlice.Layout(r.width, r.height, widths, heights, layout);
            for (int i = 0; i < n; i++)
            {
                NineSlicePiece piece = layout[i];
                PiecePixels source = slots[piece.Slot];
                if (source != null)
                {
                    canvas.Draw(source, r.x + piece.X - piece.SourceX, r.y + piece.Y - piece.SourceY,
                        new RectInt(r.x + piece.X, r.y + piece.Y, piece.Width, piece.Height));
                }
            }
        }

        private static int W(PiecePixels p) => p != null ? p.Width : 0;

        private static int H(PiecePixels p) => p != null ? p.Height : 0;

        private readonly struct PixelTarget
        {
            private readonly Color32[] _pixels;
            private readonly int _width;
            private readonly int _height;

            public PixelTarget(Color32[] pixels, int width, int height)
            {
                _pixels = pixels;
                _width = width;
                _height = height;
            }

            public void Fill(RectInt clip, Color32 colour)
            {
                int x0 = Mathf.Max(0, clip.x), y0 = Mathf.Max(0, clip.y);
                int x1 = Mathf.Min(_width, clip.xMax), y1 = Mathf.Min(_height, clip.yMax);
                for (int y = y0; y < y1; y++)
                {
                    int row = (_height - 1 - y) * _width;
                    for (int x = x0; x < x1; x++)
                    {
                        Blend(row + x, colour);
                    }
                }
            }

            // Repeats the piece from (x0, y0) over [x0, x1) × [y0, y1), clipped to clip.
            public void Tile(PiecePixels piece, RectInt clip, int x0, int y0, int x1, int y1)
            {
                if (x1 <= x0 || y1 <= y0)
                {
                    return;
                }

                var area = new RectInt(x0, y0, x1 - x0, y1 - y0);
                area.SetMinMax(Vector2Int.Max(area.min, clip.min), Vector2Int.Min(area.max, clip.max));
                if (area.width <= 0 || area.height <= 0)
                {
                    return;
                }

                for (int y = y0; y < y1; y += piece.Height)
                {
                    for (int x = x0; x < x1; x += piece.Width)
                    {
                        Draw(piece, x, y, area);
                    }
                }
            }

            public void Draw(PiecePixels piece, int px, int py, RectInt clip)
            {
                int x0 = Mathf.Max(Mathf.Max(0, clip.x), px), y0 = Mathf.Max(Mathf.Max(0, clip.y), py);
                int x1 = Mathf.Min(Mathf.Min(_width, clip.xMax), px + piece.Width);
                int y1 = Mathf.Min(Mathf.Min(_height, clip.yMax), py + piece.Height);
                Color32[] src = piece.Pixels;
                for (int y = y0; y < y1; y++)
                {
                    int row = (_height - 1 - y) * _width;
                    int srcRow = (y - py) * piece.Width;
                    for (int x = x0; x < x1; x++)
                    {
                        Blend(row + x, src[srcRow + (x - px)]);
                    }
                }
            }

            private void Blend(int index, Color32 src)
            {
                if (src.a == 0)
                {
                    return;
                }

                if (src.a == 255)
                {
                    _pixels[index] = src;
                    return;
                }

                Color32 dst = _pixels[index];
                int a = src.a;
                int under = (dst.a * (255 - a)) / 255; // the destination's weight, rounded once so channels stay ≤ 255
                int outA = a + under;
                if (outA == 0)
                {
                    return;
                }

                _pixels[index] = new Color32(
                    (byte)(((src.r * a) + (dst.r * under)) / outA),
                    (byte)(((src.g * a) + (dst.g * under)) / outA),
                    (byte)(((src.b * a) + (dst.b * under)) / outA),
                    (byte)outA);
            }
        }
    }
}
