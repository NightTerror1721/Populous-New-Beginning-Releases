using System;
using System.Collections.Generic;
using System.Globalization;
using Populous.Data.Appearance;
using Populous.Formats.Binary;
using Populous.Formats.Graphics;
using Populous.Formats.Import;
using Populous.Formats.Levels;
using Populous.Formats.Models;

namespace Populous.Conversion.Models
{
    /// <summary>
    /// The models of the original as our meshes and atlases (plan F5.8, F5.9, D20; F18.5.1): reads the object banks, their shapes
    /// and keyframes, the scenery sprites and every world's page and palette, and builds <c>models.json</c>. The editor saves
    /// the result as assets; the game will keep it in the player's pack. A missing file is a note, not an error, except when
    /// there is no object bank at all.
    /// </summary>
    public sealed class ModelConverter
    {
        /// <summary>Banks of the original.</summary>
        public const int BankCount = 9;

        /// <summary>The sprite bank of the scenery the original draws as sprites (plants, wood pile, rocks).</summary>
        public const string EffectsBankFile = "HFX0-0.DAT";

        /// <summary>The animated tiles of the BL320 pages (the same for every world).</summary>
        public const string AnimatedTilesFile = "ANIBL0-0.DAT";

        private readonly IOriginalFiles _files;
        private readonly Dictionary<int, OriginalModelBank> _banks;
        private readonly OriginalSpriteBank _effects;
        private readonly IReadOnlyList<int> _flame;
        private readonly List<string> _notes;
        private readonly List<World> _worlds;

        private ModelConverter(IOriginalFiles files, OriginalModelBank styles)
        {
            _files = files;
            _notes = new List<string>();
            _banks = ReadBanks(files, styles, _notes);
            if (_banks.Count == 0)
            {
                throw new OriginalFileMissingException("objects/OBJS0-" + ModelImportPlan.DefaultBank + ".DAT");
            }

            _effects = ReadEffects();
            OriginalShape[] shapes = files.Exists("objects/SHAPES.DAT") ? ShapesReader.Read(files.Read("objects/SHAPES.DAT"), "shapes.dat") : null;
            if (shapes == null)
            {
                _notes.Add("SHAPES.DAT not found: the buildings' models stand on their anchor cell");
            }

            Plan = ModelImportPlan.Build(_banks, _effects, shapes, ReadMorphs());
            _flame = ReadFlame();
            _worlds = FindWorlds();
            var atlases = new List<WorldModelAtlas>(_worlds.Count);
            foreach (World world in _worlds)
            {
                atlases.Add(new WorldModelAtlas(world.Id, new[] { ModelImportPlan.AtlasFile(world.Names.Letter, 0) },
                    ModelImportPlan.AtlasMaskFile(world.Names.Letter)));
            }

            Manifest = new ModelsAppearance(Plan.Models, Plan.Sets, atlases, _flame.Count);
        }

        /// <summary>What becomes a mesh, a sprite and a set.</summary>
        public ModelImportPlan Plan { get; }

        /// <summary><c>models.json</c>.</summary>
        public ModelsAppearance Manifest { get; }

        /// <summary>Frames of the building flames, 0 when they do not animate.</summary>
        public int FlameFrames => _flame.Count;

        /// <summary>What the copy lacked.</summary>
        public IReadOnlyList<string> Notes => _notes;

        /// <summary>
        /// Reads a copy and plans its models; <paramref name="styles"/> holds the records of our building styles 5-8 (null: without
        /// them). Meshes and atlases are made when asked for.
        /// </summary>
        /// <exception cref="OriginalFileMissingException">The copy has no object bank.</exception>
        /// <exception cref="OriginalFormatException">A file is damaged.</exception>
        public static ModelConverter Read(IOriginalFiles files, OriginalModelBank styles) =>
            new ModelConverter(files ?? throw new ArgumentNullException(nameof(files)), styles);

        /// <summary>The object banks of a copy, with our building styles in the campaign's (a missing bank is skipped and noted).</summary>
        public static Dictionary<int, OriginalModelBank> ReadBanks(IOriginalFiles files, OriginalModelBank styles, List<string> notes)
        {
            var banks = new Dictionary<int, OriginalModelBank>();
            if (styles == null)
            {
                notes.Add("building styles 5-8: no style bank");
            }

            for (int k = 0; k < BankCount; k++)
            {
                string suffix = "0-" + k.ToString(CultureInfo.InvariantCulture) + ".DAT";
                string objs = "objects/OBJS" + suffix;
                string facs = "objects/FACS" + suffix;
                string pnts = "objects/PNTS" + suffix;
                if (!files.Exists(objs) || !files.Exists(facs) || !files.Exists(pnts))
                {
                    notes.Add("bank " + k + ": files missing in objects");
                    continue;
                }

                OriginalModelBank bank = ModelBankReader.Read(k, files.Read(objs), files.Read(facs), files.Read(pnts), "bank " + k);
                banks[k] = styles == null ? bank : BuildingStyleModels.Extend(bank, styles);
            }

            return banks;
        }

        /// <summary>The mesh of a planned job.</summary>
        public MeshData MeshOf(ModelImportPlan.MeshJob job) =>
            ModelMeshes.Build(ModelGeometry.Build(_banks[job.Bank], job.Record, job.Layer, _flame.Count > 0, job.Points));

        /// <summary>The atlas of every world the copy has, made one at a time, in the manifest's order.</summary>
        /// <exception cref="OriginalFormatException">A page or palette is damaged.</exception>
        public IEnumerable<ModelAtlas> Atlases()
        {
            foreach (World world in _worlds)
            {
                byte[] page = ReadPage(world.Page);
                OriginalPalette palette = WorldGraphicsReader.ReadPalette(_files.Read("data/" + world.Names.Palette), world.Names.Palette);
                byte[] colours = ModelAtlasComposer.Compose(page, palette, Plan.Sprites, _effects, _flame, TintTables.TableOf(world.Landscape));
                yield return new ModelAtlas(
                    ModelImportPlan.AtlasFile(world.Names.Letter, 0), new ImageData(ModelGeometry.AtlasWidth, ModelGeometry.AtlasHeight, colours),
                    ModelImportPlan.AtlasMaskFile(world.Names.Letter),
                    new ImageData(ModelGeometry.AtlasWidth, ModelGeometry.AtlasHeight, ModelAtlasComposer.ComposeMask(page)));
            }
        }

        private byte[] ReadPage(string path)
        {
            const int Expected = ModelAtlasComposer.PageWidth * ModelAtlasComposer.PageHeight;
            byte[] page = _files.Read(path);
            return page.Length == Expected
                ? page
                : throw new OriginalFormatException(path, page.Length, "a page is " + Expected + " bytes, got " + page.Length);
        }

        // Plan F19.4.3: only the original's page (BL320); every tribe's colour comes from the shade mask at draw time, so the
        // 1.5's BL321 (tribes 5-8 in fixed colours) is not used.
        private List<World> FindWorlds()
        {
            OriginalWorldTable table = OriginalWorldTable.CreateDefault();
            var worlds = new List<World>();
            for (byte landscape = 0; landscape < LandscapeCode.Count; landscape++)
            {
                var names = new WorldFileNames(landscape);
                string page = "data/BL320-" + char.ToUpperInvariant(names.Letter) + ".DAT";
                string missing = !_files.Exists("data/" + names.Palette) ? names.Palette : !_files.Exists(page) ? page : null;
                if (missing != null)
                {
                    _notes.Add("world " + names.Letter + ": no " + missing);
                    continue;
                }

                worlds.Add(new World(landscape, table.WorldIdOf(landscape), names, page));
            }

            return worlds;
        }

        // The animated objects' keyframes (objects/MORPH0-k.DAT) of each bank that has them.
        private Dictionary<int, OriginalMorphTable> ReadMorphs()
        {
            var morphs = new Dictionary<int, OriginalMorphTable>();
            foreach (int k in _banks.Keys)
            {
                string name = "MORPH0-" + k.ToString(CultureInfo.InvariantCulture) + ".DAT";
                if (_files.Exists("objects/" + name))
                {
                    morphs[k] = OriginalMorphTable.Read(_files.Read("objects/" + name), name);
                }
                else
                {
                    _notes.Add("bank " + k + ": no morph table, its objects do not animate");
                }
            }

            return morphs;
        }

        private OriginalSpriteBank ReadEffects()
        {
            if (_files.Exists("data/" + EffectsBankFile))
            {
                return SpriteBankReader.Read(_files.Read("data/" + EffectsBankFile), EffectsBankFile);
            }

            _notes.Add("no " + EffectsBankFile + ": plants, the wood pile and rocks show the placeholder");
            return null;
        }

        // The frame tiles of the per-thing flame (tile 92); without the table the flames stay on their static tile.
        private IReadOnlyList<int> ReadFlame()
        {
            if (!_files.Exists("data/" + AnimatedTilesFile))
            {
                _notes.Add("no " + AnimatedTilesFile + ": the building flames do not animate");
                return Array.Empty<int>();
            }

            OriginalAnimatedTiles table = OriginalAnimatedTiles.Read(_files.Read("data/" + AnimatedTilesFile), AnimatedTilesFile);
            if (table.TryGetFrames(OriginalTileFlags.PerThingAnimatedTile, out IReadOnlyList<int> frames))
            {
                return frames;
            }

            _notes.Add(AnimatedTilesFile + " has no record of tile " + OriginalTileFlags.PerThingAnimatedTile + ": the building flames do not animate");
            return Array.Empty<int>();
        }

        private readonly struct World
        {
            public World(byte landscape, string id, WorldFileNames names, string page)
            {
                Landscape = landscape;
                Id = id;
                Names = names;
                Page = page;
            }

            public byte Landscape { get; }

            public string Id { get; }

            public WorldFileNames Names { get; }

            public string Page { get; }
        }
    }
}
