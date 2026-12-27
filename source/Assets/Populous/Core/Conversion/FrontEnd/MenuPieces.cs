using System;
using System.Collections.Generic;
using Populous.Conversion.Sprites;
using Populous.Formats.Graphics;

namespace Populous.Conversion.FrontEnd
{
    /// <summary>
    /// The menu pieces of the HUD atlas (plan F13.9a, D21): the 9-slices <c>menu-box</c> and <c>menu-box-small</c>, the tiles
    /// <c>fe-box</c> and the bevel <c>fe-bevel</c> (<c>feboxes</c>), and the sliders' track and knobs, of the front end
    /// (<c>feslider</c>) and in game (<c>igmslidr</c>, with the game's palette).
    /// </summary>
    public static class MenuPieces
    {
        private const int BoxTiles = 11;
        private const int BoxSprites = 19;
        private const int BevelSprites = 28;
        private const int SliderSprites = 3;
        private const int TrackBorder = 4;

        // feboxes.spr: 0 fill, 1 TL, 2-3 top, 4 TR, 5 right, 6 BL, 7-8 bottom, 9 BR, 10 left; 11-18 the 12-high top / bottom row.
        private static readonly int[] BoxPieces = { 1, 2, 4, 10, 0, 5, 6, 7, 9 };
        private static readonly int[] SmallBoxPieces = { 11, 12, 14, 10, 0, 5, 15, 16, 18 };

        // feboxes 19-27, a raised 4 px bevel, in 9-slice order TL T TR L C R BL B BR.
        private static readonly int[] BevelPieces = { 19, 20, 21, 26, 27, 22, 25, 24, 23 };

        /// <summary>The pieces with their names, at the original's size; none when the copy lacks the front end's palette.</summary>
        public static IEnumerable<(string Name, ImageData Image)> Read(IOriginalFiles files, OriginalPalette gamePalette)
        {
            OriginalPalette palette = FrontEndFiles.Palette(files, FrontEndFiles.MainPalette);
            if (palette == null)
            {
                yield break;
            }

            OriginalSpriteBank boxes = FrontEndFiles.Bank(files, "feboxes.spr");
            if (boxes != null && boxes.Count >= BoxSprites)
            {
                for (int k = 0; k < BoxTiles; k++)
                {
                    yield return ("fe-box-" + k, SpriteImages.Plain(boxes[k], palette)); // as FE_DrawBox lays them
                }

                for (int k = 0; boxes.Count >= BevelSprites && k < BevelPieces.Length; k++)
                {
                    yield return ("fe-bevel-" + k, SpriteImages.Plain(boxes[BevelPieces[k]], palette)); // scroll thumbs, separators
                }

                for (int k = 0; k < BoxPieces.Length; k++)
                {
                    yield return ("menu-box-" + k, SpriteImages.Plain(boxes[BoxPieces[k]], palette));
                    yield return ("menu-box-small-" + k, SpriteImages.Plain(boxes[SmallBoxPieces[k]], palette));
                }
            }

            foreach ((string file, string prefix, OriginalPalette colours) in new[] { ("feslider.spr", "slider", palette), ("igmslidr.spr", "igm-slider", gamePalette) })
            {
                OriginalSpriteBank slider = FrontEndFiles.Bank(files, file);
                if (slider == null || slider.Count < SliderSprites || colours == null)
                {
                    continue;
                }

                ImageData[] track = CutNine(SpriteImages.Plain(slider[0], colours), TrackBorder);
                for (int k = 0; k < track.Length; k++)
                {
                    yield return (prefix + "-track-" + k, track[k]);
                }

                yield return (prefix + "-knob", SpriteImages.Plain(slider[1], colours));
                yield return (prefix + "-knob-lit", SpriteImages.Plain(slider[2], colours));
            }
        }

        // A picture cut into a 9-slice with borders of b pixels, in the order TL T TR L C R BL B BR.
        private static ImageData[] CutNine(ImageData image, int b)
        {
            int[] xs = { 0, b, image.Width - b, image.Width };
            int[] ys = { 0, b, image.Height - b, image.Height }; // from the top
            var pieces = new ImageData[9];
            for (int k = 0; k < pieces.Length; k++)
            {
                int left = xs[k % 3], top = ys[k / 3];
                int w = xs[(k % 3) + 1] - left, h = ys[(k / 3) + 1] - top;
                var piece = new byte[w * h * 4];
                for (int y = 0; y < h; y++)
                {
                    int from = image.Height - 1 - (top + y); // bottom-up rows
                    Buffer.BlockCopy(image.Rgba, ((from * image.Width) + left) * 4, piece, (h - 1 - y) * w * 4, w * 4);
                }

                pieces[k] = new ImageData(w, h, piece);
            }

            return pieces;
        }
    }
}
