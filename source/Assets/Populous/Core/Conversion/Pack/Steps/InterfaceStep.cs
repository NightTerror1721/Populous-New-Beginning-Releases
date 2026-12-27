using System.Collections.Generic;
using System.Text;
using System.Threading;
using Populous.Conversion.FrontEnd;
using Populous.Conversion.People;
using Populous.Conversion.Sprites;
using Populous.Conversion.Texts;

namespace Populous.Conversion.Pack.Steps
{
    /// <summary>The interface: popups' icons and texts, spells, pointer and order icons, menus, both HUD looks and the shaman portraits.</summary>
    public sealed class InterfaceStep : IConversionStep
    {
        /// <inheritdoc/>
        public string Id => PackFamilies.Interface;

        /// <inheritdoc/>
        public int Weight => 8;

        /// <inheritdoc/>
        public void Run(ConversionSources sources, IPackWriter writer, CancellationToken cancel)
        {
            var notes = new List<string>();
            Write(writer, InfoSpriteConverter.Convert(sources.Files, notes), ImageUse.Pixels);
            Write(writer, SpellSpriteConverter.Convert(sources.Files, notes), ImageUse.Pixels);
            Write(writer, PointerSpriteConverter.Convert(sources.Files, notes), ImageUse.Pixels);
            Write(writer, FrontEndArtConverter.Convert(sources.Files, notes), ImageUse.Smooth);
            foreach (KeyValuePair<string, string> text in TooltipTextConverter.Convert(sources.Files, sources.Supplement.Texts))
            {
                writer.Data(text.Key, Encoding.UTF8.GetBytes(text.Value));
            }

            cancel.ThrowIfCancellationRequested();
            Dictionary<string, PeopleSheet> designs = ShamanDesigns(sources.People);
            foreach (string look in new[] { HudSpriteConverter.Classic, HudSpriteConverter.Modern })
            {
                var use = new ImageUse(PackImageFilter.Point, pixelsPerUnit: HudSpriteConverter.ScaleOf(look));
                Write(writer, HudSpriteConverter.Convert(sources.Files, look, notes), use);
                for (int design = 1; designs.TryGetValue(ShamanPortraits.SheetOf(design), out PeopleSheet sheet); design++)
                {
                    Write(writer, ShamanPortraits.Of(design, sheet.Image, sheet.Mask, look), use);
                }
            }

            sources.Note(notes);
        }

        private static void Write(IPackWriter writer, IEnumerable<ConvertedImage> images, in ImageUse use)
        {
            foreach (ConvertedImage image in images)
            {
                writer.Image(image.Path, image.Image, use);
            }
        }

        // The standing sheets of the shaman's designs, by path.
        private static Dictionary<string, PeopleSheet> ShamanDesigns(PeopleConverter people)
        {
            var designs = new Dictionary<string, PeopleSheet>();
            foreach (ComposedClip clip in people.Clips)
            {
                foreach (int variant in clip.Sheets.Keys)
                {
                    if (PeopleConverter.SheetOf(clip, variant) != ShamanPortraits.SheetOf(variant))
                    {
                        continue;
                    }

                    foreach (PeopleSheet sheet in people.SheetsOf(clip))
                    {
                        designs[sheet.Path] = sheet;
                    }

                    break;
                }
            }

            return designs;
        }
    }
}
