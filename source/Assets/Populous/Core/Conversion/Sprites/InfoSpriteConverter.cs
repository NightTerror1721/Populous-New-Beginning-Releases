using System;
using System.Collections.Generic;
using System.Globalization;
using Populous.Formats.Graphics;

namespace Populous.Conversion.Sprites
{
    /// <summary>
    /// The sprites of <c>data/hfx0-0.dat</c> the game draws itself (<see cref="HfxSprites"/>, plan F9.16) under our names: popup
    /// and command icons, the World View icons (as they are, and smoothed for the modern globe) and the chimney smoke.
    /// </summary>
    public static class InfoSpriteConverter
    {
        /// <summary>Folder of the popup and command icons.</summary>
        public const string InfoFolder = "Resources/Ui/Info";

        /// <summary>Folder of the smoothed World View icons.</summary>
        public const string WorldViewFolder = "Resources/Ui/WorldView";

        /// <summary>Folder of the World View icons in their original pixels.</summary>
        public const string WorldViewClassicFolder = WorldViewFolder + "/Classic";

        /// <summary>Folder of the chimney smoke strips.</summary>
        public const string SmokeFolder = "Resources/Fx/Smoke";

        /// <summary>Scale of the smoothed icons over the original pixels.</summary>
        public const int SmoothScale = 4;

        /// <summary>Every folder the pictures go to.</summary>
        public static readonly IReadOnlyList<string> Folders = new[] { InfoFolder, WorldViewFolder, WorldViewClassicFolder, SmokeFolder };

        /// <summary>The pictures; <paramref name="notes"/> gets the sprites the bank lacks.</summary>
        /// <exception cref="OriginalFileMissingException">The bank or the palette is missing.</exception>
        /// <exception cref="Populous.Formats.Binary.OriginalFormatException">A file is damaged.</exception>
        public static IReadOnlyList<ConvertedImage> Convert(IOriginalFiles files, List<string> notes)
        {
            OriginalSpriteBank bank = SpriteImages.ReadBank(files, HudSprites.HfxBank);
            OriginalPalette palette = SpriteImages.ReadPalette(files);
            var images = new List<ConvertedImage>();
            foreach (KeyValuePair<string, int> sprite in HfxSprites.Info)
            {
                Add(InfoFolder + "/" + sprite.Key, sprite.Value, s => SpriteImages.Plain(s, palette));
            }

            foreach (KeyValuePair<string, int> sprite in HfxSprites.WorldView)
            {
                Add(WorldViewClassicFolder + "/" + sprite.Key, sprite.Value, s => SpriteImages.Plain(s, palette));
                Add(WorldViewFolder + "/" + sprite.Key, sprite.Value, s => IconSmoother.Smooth(s, palette, SmoothScale));
            }

            foreach (KeyValuePair<string, int> strip in HfxSprites.Smoke)
            {
                for (int i = 0; i < HfxSprites.SmokeFrames; i++)
                {
                    Add(SmokeFolder + "/" + strip.Key + "-" + i.ToString("D2", CultureInfo.InvariantCulture), strip.Value + i, SpriteImages.Smoke);
                }
            }

            return images;

            void Add(string name, int index, Func<OriginalSprite, ImageData> convert)
            {
                if (SpriteImages.Has(bank, index))
                {
                    images.Add(new ConvertedImage(name + ".png", convert(bank[index])));
                }
                else if (HfxSprites.TryStandIn(name.Substring(name.LastIndexOf('/') + 1), out int standIn, out byte[] colours)
                    && SpriteImages.Has(bank, standIn))
                {
                    images.Add(new ConvertedImage(name + ".png", convert(bank[standIn].Recoloured(colours))));
                }
                else
                {
                    notes.Add(HudSprites.HfxBank + " has no sprite " + index + " (" + name + ")");
                }
            }
        }
    }
}
