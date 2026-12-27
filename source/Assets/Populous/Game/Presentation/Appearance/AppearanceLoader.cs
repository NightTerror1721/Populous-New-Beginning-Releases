using System;
using System.Collections.Generic;
using Populous.Core.Diagnostics;
using Populous.Core.Identity;
using Populous.Data.Appearance;
using Populous.Data.Definitions;
using Populous.Data.Looks;
using Populous.Data.Timing;
using Populous.Presentation.Models;
using Populous.Presentation.People;
using UnityEngine;

namespace Populous.Presentation.Appearance
{
    /// <summary>
    /// Builds the runtime catalogs from the appearance manifests (already read by App) and an asset source. Missing art
    /// becomes the placeholder and is reported once per file; loading never fails for art.
    /// </summary>
    public sealed class AppearanceLoader
    {
        /// <summary>World height of a 96-pixel cell when the manifest has none (0): until the F5.6 calibration.</summary>
        public const float DefaultCellWorldHeight = 1f;

        private const string Category = "appearance";

        private readonly IAppearanceAssetSource _assets;
        private readonly ILog _log;
        private readonly HashSet<string> _reported = new HashSet<string>(StringComparer.Ordinal);

        // Masks read so far by path (null: missing), like the sheets: read once per loader.
        private readonly Dictionary<string, Texture2D> _masks = new Dictionary<string, Texture2D>(StringComparer.Ordinal);

        // Sheets cut so far, kept for the loader's life: a match's other shaman designs reuse them (ApplyShamanDesigns).
        private readonly Dictionary<string, Sprite[]> _cutSheets = new Dictionary<string, Sprite[]>(StringComparer.Ordinal);

        public AppearanceLoader(IAppearanceAssetSource assets, ILog log)
        {
            _assets = assets ?? throw new ArgumentNullException(nameof(assets));
            _log = log;
        }

        /// <summary>Files that were missing or could not be cut, in the order found.</summary>
        public IReadOnlyCollection<string> MissingFiles => _reported;

        /// <summary>
        /// The tribes' runtime appearance from a match's palette (plan F19.4): name from each tribe's colour, UI colour as
        /// <see cref="TribePalette.TryUi"/> (the classic colours keep the original's shades). Null gives the grey placeholder for
        /// every tribe.
        /// </summary>
        public TribeAppearanceSet BuildTribes(TribePalette palette)
        {
            var byOwner = new TribeAppearance[TribeId.MaxTribes + 1];
            if (palette != null)
            {
                for (int index = 0; index < TribeId.MaxTribes; index++)
                {
                    TribeId tribe = TribeId.FromIndex(index);
                    TribeColourDefinition colour = palette.ColourOf(tribe);
                    if (colour == null || !palette.TryUi(tribe, out uint rgb))
                    {
                        continue;
                    }

                    var ui = new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
                    byOwner[tribe.Raw] = new TribeAppearance(colour.NameKey, ui);
                }
            }

            return new TribeAppearanceSet(byOwner);
        }

        /// <summary>
        /// The looks of people for every owner, with the clips' pace converted to ticks of <paramref name="rate"/>: one sheet
        /// for every owner, recoloured at draw time from its shade mask, except the shaman's, which is each owner's shaman
        /// design in <paramref name="looks"/> (null: the classic looks, design = tribe; neutral: design 1).
        /// </summary>
        public UnitAppearanceCatalog BuildPeople(PeopleAppearance manifest, TickRate rate, MatchTribeLooks looks = null)
        {
            looks = looks ?? MatchTribeLooks.Classic;
            var masks = new List<KeyValuePair<Texture, Texture>>();
            if (manifest == null)
            {
                throw new ArgumentNullException(nameof(manifest));
            }

            var pace = new TickConverter(TimeBase.Original, rate);
            PersonClip placeholderClip = PersonClip.Single("placeholder", SpriteSheets.Placeholder, true);
            var lookById = new Dictionary<string, PersonLook>(StringComparer.Ordinal);
            foreach (PersonLookDefinition definition in manifest.Looks)
            {
                var clipsByOwner = new Dictionary<string, PersonClip>[TribeId.MaxTribes + 1];
                for (int owner = TribeId.MaxTribes; owner >= 0; owner--)
                {
                    clipsByOwner[owner] = OwnerClips(definition, DesignOf(looks, owner), pace, placeholderClip, masks);
                }

                lookById[definition.Id] = new PersonLook(definition.Id, clipsByOwner, placeholderClip);
            }

            var lookByUnit = new Dictionary<string, PersonLook>(StringComparer.Ordinal);
            foreach (UnitLookBinding binding in manifest.Units)
            {
                lookByUnit[binding.UnitId] = lookById[binding.LookId];
            }

            var emptyOwners = new Dictionary<string, PersonClip>[TribeId.MaxTribes + 1];
            for (int i = 0; i < emptyOwners.Length; i++)
            {
                emptyOwners[i] = new Dictionary<string, PersonClip>(StringComparer.Ordinal);
            }

            var placeholderLook = new PersonLook("placeholder", emptyOwners, placeholderClip);
            float height = manifest.CellWorldHeightMilli > 0 ? manifest.CellWorldHeightMilli / 1000f : DefaultCellWorldHeight;
            var catalog = new UnitAppearanceCatalog(height, lookById, lookByUnit, placeholderLook, _log)
            {
                PoseClips = new PoseClipTable(manifest.PoseClips, pace.DurationToTicks(1)),
            };
            foreach (KeyValuePair<Texture, Texture> mask in masks)
            {
                catalog.SetMask(mask.Key, mask.Value);
            }

            return catalog;
        }

        /// <summary>
        /// Gives every owner of <paramref name="catalog"/> (built by <see cref="BuildPeople"/> from <paramref name="manifest"/>)
        /// its shaman design in <paramref name="looks"/>: the looks with per-design clips get new clip tables, cut once per
        /// sheet for the loader's life (plan F19.4.5: a level or setup may pick another design than the defaults). Call between
        /// matches, before the person tables are built.
        /// </summary>
        public void ApplyShamanDesigns(UnitAppearanceCatalog catalog, PeopleAppearance manifest, TickRate rate, MatchTribeLooks looks)
        {
            if (catalog == null)
            {
                throw new ArgumentNullException(nameof(catalog));
            }

            if (manifest == null)
            {
                throw new ArgumentNullException(nameof(manifest));
            }

            looks = looks ?? MatchTribeLooks.Classic;
            var pace = new TickConverter(TimeBase.Original, rate);
            var masks = new List<KeyValuePair<Texture, Texture>>();
            foreach (PersonLookDefinition definition in manifest.Looks)
            {
                if (!HasDesigns(definition) || !catalog.TryGetLookById(definition.Id, out PersonLook look))
                {
                    continue;
                }

                for (int owner = 1; owner <= TribeId.MaxTribes; owner++)
                {
                    look.SetOwnerClips(owner, OwnerClips(definition, DesignOf(looks, owner), pace, look.Fallback, masks));
                }
            }

            foreach (KeyValuePair<Texture, Texture> mask in masks)
            {
                catalog.SetMask(mask.Key, mask.Value);
            }
        }

        /// <summary>The models catalog (meshes and atlases are fetched from the asset source when first used).</summary>
        public ModelAppearanceCatalog BuildModels(ModelsAppearance manifest, Mesh placeholder)
        {
            if (manifest == null)
            {
                throw new ArgumentNullException(nameof(manifest));
            }

            return new ModelAppearanceCatalog(manifest, _assets, placeholder, _log);
        }

        // An owner's shaman design (neutral: design 1).
        private static int DesignOf(MatchTribeLooks looks, int owner) => owner == 0 ? 1 : looks.Get(TribeId.FromRaw(owner)).ShamanDesign;

        private static bool HasDesigns(PersonLookDefinition definition)
        {
            foreach (PersonClipDefinition clip in definition.Clips)
            {
                if (clip.IsPerDesign)
                {
                    return true;
                }
            }

            return false;
        }

        // One owner's clips of a look: per-design clips from that design's sheet, the placeholder for art that is missing.
        private Dictionary<string, PersonClip> OwnerClips(PersonLookDefinition definition, int design, TickConverter pace,
            PersonClip placeholderClip, List<KeyValuePair<Texture, Texture>> masks)
        {
            var clips = new Dictionary<string, PersonClip>(definition.Clips.Count, StringComparer.Ordinal);
            foreach (PersonClipDefinition clip in definition.Clips)
            {
                clips[clip.Name] = BuildClip(clip, design, pace, _cutSheets, masks) ?? placeholderClip;
            }

            return clips;
        }

        // The clip's sheet for a shaman design (the one sheet when the clip is not per design), and its mask (the catalog keeps one per sheet).
        private PersonClip BuildClip(PersonClipDefinition clip, int design, TickConverter pace,
            Dictionary<string, Sprite[]> cutSheets, List<KeyValuePair<Texture, Texture>> masks)
        {
            string path = clip.SheetFor(design);
            if (!TryCells(clip, path, cutSheets, report: true, out Sprite[] cells))
            {
                return null;
            }

            string maskPath = clip.MaskFor(design);
            Texture2D mask = maskPath != null ? MaskAt(maskPath, clip.Name) : null;
            if (mask != null)
            {
                masks.Add(new KeyValuePair<Texture, Texture>(cells[0].texture, mask));
            }

            return new PersonClip(clip.Name, clip.FramesPerDirection, pace.DurationToTicks(clip.TurnsPerFrame), clip.Loops, cells, false);
        }

        // A shade mask, read once per path (null when missing: reported once).
        private Texture2D MaskAt(string path, string clipName)
        {
            if (_masks.TryGetValue(path, out Texture2D mask))
            {
                return mask;
            }

            if (!_assets.TryGetTexture(path, out mask) || mask == null)
            {
                mask = null;
                if (_reported.Add(path) && _log != null && _log.IsEnabled(LogLevel.Warning))
                {
                    _log.Write(LogLevel.Warning, Category, "missing shade mask \"" + path + "\" (clip " + clipName
                        + "): its tribe colours stay the art's own");
                }
            }

            _masks[path] = mask;
            return mask;
        }

        private static string CutKey(PersonClipDefinition clip, string path) =>
            path + "|" + clip.CellWidth + "x" + clip.CellHeight + "|" + clip.PivotX + "," + clip.PivotY;

        private bool TryCells(PersonClipDefinition clip, string path, Dictionary<string, Sprite[]> cutSheets, bool report,
            out Sprite[] cells)
        {
            // A cut depends on the cell and the pivot as well as the file: two clips may share a sheet with other cells.
            string key = CutKey(clip, path);
            if (cutSheets.TryGetValue(key, out cells))
            {
                return cells != null && Fits(clip, cells);
            }

            bool found = _assets.TryGetSheet(path, clip.CellWidth, clip.CellHeight, clip.PivotX, clip.PivotY, out cells)
                && cells != null && Fits(clip, cells);
            if (!found)
            {
                if (report && _reported.Add(path) && _log != null && _log.IsEnabled(LogLevel.Warning))
                {
                    _log.Write(LogLevel.Warning, Category, "missing or unreadable sheet \"" + path + "\" (clip " + clip.Name
                        + ", needs " + clip.FramesPerDirection + " columns and " + PersonClip.Directions + " rows of "
                        + clip.CellWidth + " x " + clip.CellHeight + "); showing the placeholder");
                }
            }

            cutSheets[key] = cells;
            return found;
        }

        // A sheet holds one column per frame and one row per direction (at least 8; extra rows are ignored).
        private static bool Fits(PersonClipDefinition clip, Sprite[] cells)
        {
            if (cells.Length < PersonClip.Directions * clip.FramesPerDirection || cells[0] == null)
            {
                return false;
            }

            Texture texture = cells[0].texture;
            return texture == null
                || (texture.width / clip.CellWidth == clip.FramesPerDirection && texture.height / clip.CellHeight >= PersonClip.Directions);
        }
    }
}
