using System.Collections.Generic;
using Populous.Conversion.FrontEnd;
using Populous.Formats.Graphics;

namespace Populous.Conversion.Sprites
{
    /// <summary>
    /// The in-game HUD's sprites (plan F13.1, D8): the panel pieces and icons of <c>data/hfx0-0.dat</c> (<see cref="HudSprites"/>,
    /// <see cref="SpellUiSprites.IconSprites"/>) and the menu pieces of <c>data/fenew</c>, once a theme: Classic at 1:1, Modern
    /// twice the size by Scale2x.
    /// </summary>
    public static class HudSpriteConverter
    {
        /// <summary>Folder of the themes' folders.</summary>
        public const string Folder = "Art/Interface/Hud";

        /// <summary>The look with the original's pixels.</summary>
        public const string Classic = "Classic";

        /// <summary>The look at twice the size.</summary>
        public const string Modern = "Modern";

        /// <summary>Folder of a look's sprites.</summary>
        public static string FolderOf(string look) => Folder + "/" + look;

        /// <summary>Size of a look's pixels over the original's.</summary>
        public static int ScaleOf(string look) => look == Modern ? 2 : 1;

        /// <summary><paramref name="image"/> at the look's scale.</summary>
        public static ImageData Scaled(ImageData image, string look) => ScaleOf(look) == 2 ? SpriteImages.Scale2x(image) : image;

        /// <summary>The pictures of a look; <paramref name="notes"/> gets what the copy lacks.</summary>
        /// <exception cref="OriginalFileMissingException">The bank or the palette is missing.</exception>
        /// <exception cref="Populous.Formats.Binary.OriginalFormatException">A file is damaged.</exception>
        public static IReadOnlyList<ConvertedImage> Convert(IOriginalFiles files, string look, List<string> notes)
        {
            OriginalSpriteBank hfx = SpriteImages.ReadBank(files, HudSprites.HfxBank);
            OriginalPalette palette = SpriteImages.ReadPalette(files);
            var images = new List<ConvertedImage>();
            foreach ((string name, int index) in Sprites())
            {
                if (SpriteImages.Has(hfx, index))
                {
                    Add(name, SpriteImages.Plain(hfx[index], palette));
                }
                else
                {
                    notes.Add(HudSprites.HfxBank + " has no sprite " + index + " (" + name + ")");
                }
            }

            // F13.9a (D21): the menu boxes and sliders join the same atlas.
            foreach ((string name, ImageData image) in MenuPieces.Read(files, palette))
            {
                Add(name, image);
            }

            return images;

            void Add(string name, ImageData image) => images.Add(new ConvertedImage(FolderOf(look) + "/" + name + ".png", Scaled(image, look)));
        }

        // The panel pieces, then the spell and building icons of the same bank (one atlas per theme, D20 (2)).
        private static IEnumerable<(string Name, int Index)> Sprites()
        {
            foreach ((string name, int index) in HudSprites.All())
            {
                yield return (name, index);
            }

            foreach (SpellUiSprite icon in SpellUiSprites.IconSprites())
            {
                yield return (icon.Name, icon.Index);
            }
        }
    }
}
