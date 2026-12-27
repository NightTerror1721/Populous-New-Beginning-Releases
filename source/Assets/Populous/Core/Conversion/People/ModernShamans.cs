using System;
using System.Collections.Generic;
using Populous.Formats.Animations;
using Populous.Formats.Graphics;

namespace Populous.Conversion.People
{
    /// <summary>
    /// The sprites of shaman designs 5-8 (plan F18.5.6, D11): community art of the 1.5, whose bank <c>HSPR1-0.DAT</c> a clean copy
    /// lacks. The game ships what differs from the original's own shamans (<see cref="SpriteBankPatch"/>); applied to the
    /// player's bank it gives the same sprites as the 1.5's.
    /// </summary>
    public static class ModernShamans
    {
        internal const string OriginalBank = "HSPR0-0.DAT";
        internal const string ModernBank = "HSPR1-0.DAT";
        private const string PatchName = "shamans-5-8";

        /// <summary>The bank of designs 5-8: the copy's own, else <paramref name="patch"/> over <paramref name="original"/>.</summary>
        /// <exception cref="OriginalFileMissingException">The copy has none and there is no patch.</exception>
        /// <exception cref="Populous.Formats.Binary.OriginalFormatException">The bank or the patch is damaged.</exception>
        public static OriginalSpriteBank Bank(IOriginalFiles files, OriginalSpriteBank original, byte[] patch)
        {
            const string Path = "data/" + ModernBank;
            return patch == null || files.Exists(Path)
                ? SpriteBankReader.Read(files.Read(Path), ModernBank)
                : SpriteBankPatch.Apply(original, patch, PatchName);
        }

        /// <summary>The patch, from a copy with the 1.5: the sprites designs 5-8 draw, nothing else.</summary>
        public static byte[] Extract(IOriginalFiles files)
        {
            if (files == null)
            {
                throw new ArgumentNullException(nameof(files));
            }

            OriginalAnimationTables tables = PeopleConverter.ReadTables(files);
            return SpriteBankPatch.Create(SpriteBankReader.Read(files.Read("data/" + OriginalBank), OriginalBank),
                SpriteBankReader.Read(files.Read("data/" + ModernBank), ModernBank), SpritesOf(tables));
        }

        /// <summary>The sprites designs 5-8 draw.</summary>
        public static ISet<int> SpritesOf(OriginalAnimationTables tables)
        {
            var sprites = new HashSet<int>();
            foreach (PeopleClipSource clip in PeopleImportPlan.Build(tables.AnimationCount).Clips)
            {
                for (int design = OriginalPersonAnimations.TribeLayers + 1; clip.PerDesign && design <= PeopleSheetComposer.Designs; design++)
                {
                    int layer = PeopleSheetComposer.LayerOf(clip, design);
                    int animation = clip.AnimationFor(layer);
                    for (int direction = 0; direction < OriginalAnimationTables.Directions; direction++)
                    {
                        for (int step = 0; step < tables.FramesPerDirection(animation, direction); step++)
                        {
                            AddFrame(tables, tables.FrameAt(animation, direction, step), layer, clip.Variant, sprites);
                        }
                    }
                }
            }

            return sprites;
        }

        private static void AddFrame(OriginalAnimationTables tables, int frame, int layer, PersonVariant variant, HashSet<int> sprites)
        {
            int guard = tables.ElementCount;
            for (int i = tables.FirstElement(frame); i != 0 && guard-- > 0; i = tables.Element(i).Next)
            {
                OriginalFrameElement element = tables.Element(i);
                if (PersonFrameComposer.IsDrawn(element, layer, variant, shadows: true))
                {
                    sprites.Add(element.Sprite);
                }
            }
        }
    }
}
