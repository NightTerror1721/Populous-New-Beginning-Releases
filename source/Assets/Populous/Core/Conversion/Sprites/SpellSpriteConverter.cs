using System.Collections.Generic;
using Populous.Formats.Graphics;

namespace Populous.Conversion.Sprites
{
    /// <summary>
    /// The sprites of the spell panel, the cast cursor and the range ring (<see cref="SpellUiSprites"/>) from
    /// <c>data/hfx0-0.dat</c> and <c>data/POINT0-0.DAT</c> under our names. The tinted ones (ring dots, sparkles) are decoded
    /// with the tints of world 0 at variant 0, as the 1.5's hardware renderer draws them.
    /// </summary>
    public static class SpellSpriteConverter
    {
        /// <summary>Folder of the panel and ring sprites.</summary>
        public const string SpellsFolder = "Resources/Ui/Spells";

        /// <summary>Folder of the cursor sprites.</summary>
        public const string CursorFolder = "Resources/Ui/Cursor";

        /// <summary>Every folder the pictures go to.</summary>
        public static readonly IReadOnlyList<string> Folders = new[] { SpellsFolder, CursorFolder };

        /// <summary>The pictures; <paramref name="notes"/> gets the sprites the banks lack.</summary>
        /// <exception cref="OriginalFileMissingException">A bank or the palette is missing.</exception>
        /// <exception cref="Populous.Formats.Binary.OriginalFormatException">A file is damaged.</exception>
        public static IReadOnlyList<ConvertedImage> Convert(IOriginalFiles files, List<string> notes)
        {
            OriginalSpriteBank hfx = SpriteImages.ReadBank(files, SpellUiSprites.HfxBank);
            OriginalSpriteBank pointer = SpriteImages.ReadBank(files, SpellUiSprites.PointerBank);
            OriginalPalette palette = SpriteImages.ReadPalette(files);
            byte[] ghost = SpriteImages.ReadGhostTable(files);
            byte[] tint = TintTables.TableOf(0);
            var images = new List<ConvertedImage>();
            foreach (SpellUiSprite sprite in SpellUiSprites.All())
            {
                OriginalSpriteBank bank = sprite.PointerBank ? pointer : hfx;
                if (!SpriteImages.Has(bank, sprite.Index))
                {
                    notes.Add(bank.SourceName + " has no sprite " + sprite.Index + " (" + sprite.Name + ")");
                    continue;
                }

                EffectSpriteBlend blend = sprite.Tinted ? EffectSpriteBlend.Tinted : EffectSpriteBlend.Opaque;
                images.Add(new ConvertedImage((sprite.PointerBank ? CursorFolder : SpellsFolder) + "/" + sprite.Name + ".png",
                    SpriteImages.Blended(bank[sprite.Index], palette, blend, 0, tint, ghost)));
            }

            return images;
        }
    }
}
