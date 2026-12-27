using System;
using System.Collections.Generic;
using System.Globalization;
using Populous.Core.Identity;
using Populous.Data.Appearance;
using Populous.Data.Definitions;
using Populous.Formats.Animations;
using Populous.Formats.Graphics;

namespace Populous.Conversion.People
{
    /// <summary>
    /// The people of the original as our sheets (plan F5.5, D20; F18.5.1): reads the animation tables, the sprite banks and the
    /// palette, composes every clip of the <see cref="PeopleImportPlan"/> and builds <c>people.json</c>. The editor saves the
    /// result as assets; the game will keep it in the player's pack.
    /// </summary>
    public sealed class PeopleConverter
    {
        /// <summary>Alpha of shadow pixels.</summary>
        public const byte ShadowAlpha = 96;

        /// <summary>
        /// World height of a 96-pixel cell, in thousandths of a cell, so that a person has its stored pixel size at the view's
        /// focus, as in the original and the 1.5 at their normal view: the projection is K / (32 · (E + z)) pixels per render
        /// unit (256 per cell), with K = 40,786 and E = 6,500 in both VCONFIG0 (640 × 480) and VCONFIG1 mode 11 (1920 × 1080),
        /// so 96 pixels at the focus (z = 0) are 96 · 32 · 6,500 / 40,786 = 489.6 render units = 1.912 cells.
        /// </summary>
        public const int OriginalCellWorldHeightMilli = 1912;

        private static readonly string[] LookOfRole =
        {
            // The Angel of Death has none: its person is invisible, its 3D body is drawn instead (models.json); the original's
            // AOD animations stay imported as the look "angel", which no unit uses.
            "brave", "warrior", "preacher", "spy", "firewarrior", "shaman", "wild", null, null,
        };

        private readonly OriginalPalette _palette;

        private PeopleConverter(PeopleImportPlan plan, List<ComposedClip> clips, OriginalPalette palette)
        {
            Plan = plan;
            Clips = clips;
            _palette = palette;
        }

        /// <summary>What becomes a clip.</summary>
        public PeopleImportPlan Plan { get; }

        /// <summary>The composed clips, in the plan's order.</summary>
        public IReadOnlyList<ComposedClip> Clips { get; }

        /// <summary>
        /// Reads a copy and composes every clip. <paramref name="modernShamans"/> is the game's own patch for the shaman designs
        /// 5-8 (<see cref="ModernShamans"/>), used when the copy has not the 1.5's bank.
        /// </summary>
        /// <exception cref="OriginalFileMissingException">A file is missing.</exception>
        /// <exception cref="Populous.Formats.Binary.OriginalFormatException">A file is damaged.</exception>
        public static PeopleConverter Read(IOriginalFiles files, byte[] modernShamans = null)
        {
            if (files == null)
            {
                throw new ArgumentNullException(nameof(files));
            }

            OriginalAnimationTables tables = ReadTables(files);
            OriginalSpriteBank original = SpriteBankReader.Read(files.Read("data/" + ModernShamans.OriginalBank), ModernShamans.OriginalBank);
            var banks = new[] { original, ModernShamans.Bank(files, original, modernShamans) };
            OriginalPalette palette = WorldGraphicsReader.ReadPalette(files.Read("data/pal0-0.dat"), "pal0-0.dat");
            PeopleImportPlan plan = PeopleImportPlan.Build(tables.AnimationCount);
            var clips = new List<ComposedClip>(plan.Clips.Count);
            foreach (PeopleClipSource clip in plan.Clips)
            {
                clips.Add(PeopleSheetComposer.Compose(clip, tables, banks));
            }

            return new PeopleConverter(plan, clips, palette);
        }

        internal static OriginalAnimationTables ReadTables(IOriginalFiles files) => PersonAnimationReader.Read(files.Read("data/VSTART-0.ANI"),
            files.Read("data/VFRA-0.ANI"), files.Read("data/VELE-0.ANI"), "data/V*-0.ANI");

        /// <summary>The sheets of a clip, one per variant, made one at a time.</summary>
        public IEnumerable<PeopleSheet> SheetsOf(ComposedClip clip)
        {
            foreach (KeyValuePair<int, byte[]> sheet in clip.Sheets)
            {
                var image = new ImageData(clip.SheetWidth, clip.SheetHeight,
                    PeopleSheetComposer.ToRgbaBottomUp(sheet.Value, clip.SheetWidth, clip.SheetHeight, _palette, ShadowAlpha));
                ImageData mask = clip.Masks.TryGetValue(sheet.Key, out byte[] shades)
                    ? new ImageData(clip.SheetWidth, clip.SheetHeight,
                        PeopleSheetComposer.MaskToRgbaBottomUp(shades, clip.SheetWidth, clip.SheetHeight))
                    : null;
                yield return new PeopleSheet(SheetOf(clip, sheet.Key), image, mask != null ? MaskOf(clip, sheet.Key) : null, mask);
            }
        }

        /// <summary>Sheet path of one variant (0, or shaman design 1-8), relative to the content root.</summary>
        public static string SheetOf(ComposedClip clip, int variant) =>
            clip.Source.SheetPath.Replace(PersonClipDefinition.DesignPlaceholder, variant.ToString(CultureInfo.InvariantCulture));

        /// <summary>Mask path of one variant, relative to the content root (null for a neutral clip).</summary>
        public static string MaskOf(ComposedClip clip, int variant) =>
            clip.Source.MaskPath?.Replace(PersonClipDefinition.DesignPlaceholder, variant.ToString(CultureInfo.InvariantCulture));

        /// <summary>The clip of the death <c>electrocuted</c> in every look.</summary>
        public const string ElectrocutedClip = "electrocuted";

        private static readonly int[] ElectrocutedEntries = { 0, 166, 166, 166, 166, 166, 26, 167 };

        // A clip of a look that draws another entry's clip (its sheet, frames and timing), added under a name of ours.
        private static void AddAlias(List<PersonClipDefinition> lookClips, IReadOnlyList<ComposedClip> clips, string look, string name, int[] entries)
        {
            int index = Array.IndexOf(PeopleImportPlan.LookOrder, look);
            if (index < 0 || index >= entries.Length || lookClips.Count == 0)
            {
                return;
            }

            string sourceLook = OriginalPersonAnimations.LookOf(entries[index]);
            string sourceClip = OriginalPersonAnimations.ClipOf(entries[index]);
            foreach (ComposedClip clip in clips)
            {
                if (clip.Source.Look == sourceLook && clip.Source.Clip == sourceClip)
                {
                    lookClips.Add(new PersonClipDefinition(name, clip.FramesPerDirection, clip.Source.TurnsPerFrame, clip.Source.Loops,
                        clip.CellWidth, clip.CellHeight, clip.PivotX, clip.PivotY, clip.Source.SheetPath, clip.Source.MaskPath));
                    return;
                }
            }
        }

        /// <summary>
        /// <c>people.json</c> from the composed clips; units bound by their role; <paramref name="poseClips"/> (the
        /// hand-written rows) as they are.
        /// </summary>
        public static PeopleAppearance BuildManifest(IReadOnlyList<ComposedClip> clips, GameDefinitions definitions,
            IReadOnlyList<PoseClipDefinition> poseClips = null)
        {
            var looks = new List<PersonLookDefinition>();
            var lookIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (string look in PeopleImportPlan.LookOrder)
            {
                var lookClips = new List<PersonClipDefinition>();
                foreach (ComposedClip clip in clips)
                {
                    if (clip.Source.Look == look)
                    {
                        lookClips.Add(new PersonClipDefinition(clip.Source.Clip, clip.FramesPerDirection, clip.Source.TurnsPerFrame,
                            clip.Source.Loops, clip.CellWidth, clip.CellHeight, clip.PivotX, clip.PivotY, clip.Source.SheetPath,
                            clip.Source.MaskPath));
                    }
                }

                AddAlias(lookClips, clips, look, ElectrocutedClip, ElectrocutedEntries);
                if (lookClips.Count > 0)
                {
                    looks.Add(new PersonLookDefinition(look, lookClips));
                    lookIds.Add(look);
                }
            }

            var units = new List<UnitLookBinding>();
            if (definitions != null)
            {
                foreach (UnitDefinition unit in definitions.Units)
                {
                    int role = (int)unit.Role;
                    string look = role < LookOfRole.Length ? LookOfRole[role] : null;
                    if (look != null && lookIds.Contains(look))
                    {
                        units.Add(new UnitLookBinding(unit.Id, look));
                    }
                }
            }

            return new PeopleAppearance(OriginalCellWorldHeightMilli, looks, units, poseClips);
        }
    }
}
