using System;
using System.Collections.Generic;
using System.Globalization;
using Populous.Core.Identity;
using Populous.Data.Appearance;
using Populous.Formats.Graphics;
using Populous.Formats.Models;

namespace Populous.Conversion.Models
{
    /// <summary>
    /// What <c>Populous &gt; Import &gt; Models</c> makes from the original's object banks (plan F5.8, F5.9, D20), without
    /// touching Unity: one model per non-empty record of every bank (and one per tribe layer when the record has faces on tribe
    /// tiles), and one model set per bank binding the scenery and building definitions to their records. Records no definition
    /// uses are imported and listed as unclassified.
    /// </summary>
    public sealed class ModelImportPlan
    {
        /// <summary>Namespace of the original's models and sets.</summary>
        public const string Namespace = "original";

        /// <summary>Folder of the bank mesh files, relative to the content root.</summary>
        public const string MeshFolder = "Art/Models";

        /// <summary>Folder of the world atlases, relative to the content root.</summary>
        public const string AtlasFolder = "Art/Models/Atlases";

        /// <summary>
        /// Scenery definition → record for the types drawn as 3D objects. Portal (26) and island (12) name records that are
        /// empty in the campaign's banks, so they stay unbound there.
        /// </summary>
        public static readonly (string Definition, int Record)[] SceneryRecords =
        {
            ("tree-1", 13), ("tree-2", 14), ("tree-3", 15), ("tree-4", 16), ("tree-5", 17), ("tree-6", 18),
            ("stone-head", 45), ("fire", 5), ("pillar", 30), ("portal", 26), ("island", 12), ("bridge", 18),
            ("dormant-tree", 0), ("top-scenery", 44), ("sub-scenery", 39),

            // The other looks of the stone head: totem pole, obelisk, gargoyle and the two other heads, each a worship site of
            // its own.
            ("totem-pole", 149), ("obelisk", 8), ("gargoyle", 157), ("stone-head-147", 147), ("stone-head-146", 146),
        };

        /// <summary>The permanent head's second look, shown while it is worshipped (in the original: object 146 for
        /// 147).</summary>
        public const int WorshippedHeadRecord = 146;

        /// <summary>The worship sites' sound while their keyframes loop (in the original: 0xc1).</summary>
        public const string HeadPraySound = "original/stone-head";

        /// <summary>
        /// How a worship site's model shows its trigger's state: the stone head holds frame 1 while idle and loops while
        /// active; the totem pole holds 1 idle, 7 active and loops while worshipped; the obelisk holds 1 and plays to 49 once
        /// lit; the permanent head shows the model 146 while worshipped; the gargoyle keeps its model (a site only for its
        /// sinking dust); the vault's door is shut 154 (keyframe 1), open 153 (0) and closed 155 (2), each change over 40
        /// frames. Null for the others.
        /// </summary>
        public static SiteLookDefinition SiteLookOf(string definition)
        {
            switch (definition)
            {
                case "stone-head":
                    return new SiteLookDefinition(new[] { new SiteFrameRule(SiteAnimation.Hold, 1, 0), new SiteFrameRule(SiteAnimation.Loop, 0, 0) },
                        HeadPraySound, default);
                case "totem-pole":
                    return new SiteLookDefinition(new[]
                    {
                        new SiteFrameRule(SiteAnimation.Hold, 1, 0), new SiteFrameRule(SiteAnimation.Hold, 7, 0), new SiteFrameRule(SiteAnimation.Loop, 0, 0),
                    }, HeadPraySound, default);
                case "obelisk":
                    return new SiteLookDefinition(new[] { new SiteFrameRule(SiteAnimation.Hold, 1, 0), default, default, new SiteFrameRule(SiteAnimation.PlayTo, 49, 0) },
                        null, default);
                case "stone-head-147":
                    return new SiteLookDefinition(new[] { new SiteFrameRule(SiteAnimation.None, 0, 0), default, new SiteFrameRule(SiteAnimation.None, 0, 1) },
                        null, default);
                case "gargoyle":
                    // No keyframes: a site for its sinking dust only.
                    return new SiteLookDefinition(new[] { new SiteFrameRule(SiteAnimation.None, 0, 0) }, null, default);
                case "vault-of-knowledge":
                    return new SiteLookDefinition(Array.Empty<SiteFrameRule>(), null, new SiteDoorFrames(1, 0, 2, 40, 30)); // the door at 30 a second (Krampus: as the 1.5)
                default:
                    return null;
            }
        }

        /// <summary>
        /// Scenery whose flames start at a frame of their own (the buildings share the turn's frame).
        /// </summary>
        public static readonly string[] PerEntityFlames = { "fire" };

        /// <summary>
        /// Scenery that takes the default bank's object where a bank's own record is empty (ours; the original draws nothing
        /// there): banks 0 and 7 have no fire, so lightning and firestorm left the ground bare. Its flames are the tile that
        /// every world atlas has.
        /// </summary>
        public static readonly string[] SharedScenery = { "fire" };

        /// <summary>The flame phase the importer writes for a scenery definition.</summary>
        public static ModelFlamePhase FlamePhaseOf(string definition) =>
            Array.IndexOf(PerEntityFlames, definition) >= 0 ? ModelFlamePhase.PerEntity : ModelFlamePhase.Shared;

        /// <summary>
        /// Scenery drawn as sprites, not objects (draw kind 0): numbers of the effects sprite bank <c>data/hfx0-0.dat</c>.
        /// Plants 2 and 3 and the wood pile 23 have one; the rock picks one of 346-349 from its position
        /// (((x &gt;&gt; 6) + (z &gt;&gt; 6)) &amp; 3). None is animated or turned. The importer writes them into every world
        /// atlas, under the palette colours, so they take the world's colours like the original's blit.
        /// </summary>
        public static readonly (string Definition, int[] Sprites, ModelChoiceRule Choose)[] ScenerySprites =
        {
            ("plant-1", new[] { 2 }, ModelChoiceRule.Cell), ("plant-2", new[] { 3 }, ModelChoiceRule.Cell),
            ("wood-pile", new[] { 23 }, ModelChoiceRule.Cell), ("rock", new[] { 346, 347, 348, 349 }, ModelChoiceRule.Position),
        };

        /// <summary>Left of the sprite area of a world atlas (the right half, under the palette colours).</summary>
        public const int SpritesLeft = ModelGeometry.ColoursLeft;

        /// <summary>Top of the sprite area of a world atlas (under the 16 rows of palette blocks).</summary>
        public const int SpritesTop = 16 * ModelGeometry.ColourBlock;

        /// <summary>Pixels between two sprites of the atlas (so point sampling never bleeds a neighbour in).</summary>
        public const int SpriteGap = 1;

        /// <summary>Where one sprite of the effects bank goes in every world atlas.</summary>
        public readonly struct SpriteSlot
        {
            public SpriteSlot(int sprite, int x, int y, int width, int height)
            {
                Sprite = sprite;
                X = x;
                Y = y;
                Width = width;
                Height = height;
            }

            /// <summary>Number in the effects bank.</summary>
            public int Sprite { get; }

            /// <summary>Left in the atlas (pixels).</summary>
            public int X { get; }

            /// <summary>Top in the atlas (pixels from the top).</summary>
            public int Y { get; }

            public int Width { get; }

            public int Height { get; }
        }

        /// <summary>
        /// Building definition → first record, and how the owner picks its record: <see cref="BuildingRule.Single"/> one record
        /// for every owner; <see cref="BuildingRule.PerOwner"/> record + owner (0 … 3); <see cref="BuildingRule.Hut"/> a base
        /// of 107, 119 or 131 picked per thing, + size + 3 · owner (0x40 per owner), from
        /// <see cref="OriginalBuildingModels.Rows"/>.
        /// </summary>
        public static readonly (string Definition, int Record, BuildingRule Rule)[] BuildingRecords =
            System.Array.ConvertAll(OriginalBuildingModels.Rows, row => (row.Definition, row.Record, (BuildingRule)(int)row.Rule));

        /// <summary>
        /// Vehicle definition → object record: boat 143, balloon 144, one record for every owner (tribe colours by layer).
        /// </summary>
        public static readonly (string Definition, int Record)[] VehicleRecords = { ("boat", 143), ("balloon", 144) };

        /// <summary>
        /// Unit definition → the objects of its body by pose (choice = pose, <see cref="ModelChoiceRule.Pose"/>): the Angel of
        /// Death's person is invisible and its type-6 body shows 0x45 flying, 0x3e diving. Bound only in banks whose morph
        /// table animates both (bank 0 holds other objects at those numbers; its angel is 107 / 100).
        /// </summary>
        public static readonly (string Definition, int[] Poses)[] UnitRecords = { ("angel-of-death", new[] { 0x45, 0x3e }) };

        /// <summary>The three hut shapes the original picks from.</summary>
        public static readonly int[] HutBases = OriginalBuildingModels.HutBases;

        /// <summary>How a building's record follows its owner.</summary>
        public enum BuildingRule
        {
            Single,
            PerOwner,
            Hut,
        }

        /// <summary>One mesh to build.</summary>
        public readonly struct MeshJob
        {
            public MeshJob(int bank, int record, int layer, string modelId, string meshName, int points = -1)
            {
                Points = points;
                Bank = bank;
                Record = record;
                Layer = layer;
                ModelId = modelId;
                MeshName = meshName;
            }

            public int Bank { get; }

            public int Record { get; }

            /// <summary>Tribe layer of the tiles (0 when the record has no tribe faces).</summary>
            public int Layer { get; }

            public string ModelId { get; }

            public string MeshName { get; }

            /// <summary>The object whose points the mesh takes (a keyframe of <see cref="Record"/>), or -1: its own.</summary>
            public int Points { get; }
        }

        private ModelImportPlan()
        {
        }

        /// <summary>Every mesh, bank by bank, record by record.</summary>
        public List<MeshJob> Meshes { get; } = new List<MeshJob>();

        /// <summary>The model definitions (one per mesh).</summary>
        public List<ModelDefinition> Models { get; } = new List<ModelDefinition>();

        private readonly Dictionary<string, ModelPlacement> _placements = new Dictionary<string, ModelPlacement>(StringComparer.Ordinal);
        private OriginalShape[] _shapes;
        private IReadOnlyDictionary<int, OriginalMorphTable> _morphs;

        /// <summary>One set per bank, the campaign's default (bank 2) first.</summary>
        public List<ModelSetDefinition> Sets { get; } = new List<ModelSetDefinition>();

        /// <summary>Records bound by no definition, per bank (the import report lists them).</summary>
        public SortedDictionary<int, List<int>> Unclassified { get; } = new SortedDictionary<int, List<int>>();

        /// <summary>The sprites written into every world atlas, in the order of <see cref="ScenerySprites"/>.</summary>
        public List<SpriteSlot> Sprites { get; } = new List<SpriteSlot>();

        /// <summary>Sprite definitions that cannot be drawn (no effects bank, or a sprite it lacks).</summary>
        public List<string> UnboundSprites { get; } = new List<string>();

        /// <summary>Definitions a bank cannot draw (their record is missing or empty), per bank.</summary>
        public SortedDictionary<int, List<string>> Unbound { get; } = new SortedDictionary<int, List<string>>();

        /// <summary>Bank of the campaign's levels with object bank 0 (the game loads bank 2 for them).</summary>
        public const int DefaultBank = 2;

        /// <summary>Id of a bank's model set ("original/bank-2").</summary>
        public static string SetId(int bank) => Namespace + "/bank-" + bank.ToString(CultureInfo.InvariantCulture);

        /// <summary>Id of a model ("original/b2-107", or "original/b2-030-t1" for a tribe layer).</summary>
        public static string ModelId(int bank, int record, int layer, bool layered) =>
            Namespace + "/b" + bank.ToString(CultureInfo.InvariantCulture) + "-" + MeshName(record, layer, layered);

        /// <summary>Mesh name inside its bank file ("107", "030-t1").</summary>
        public static string MeshName(int record, int layer, bool layered) =>
            record.ToString("000", CultureInfo.InvariantCulture) + (layered ? "-t" + layer.ToString(CultureInfo.InvariantCulture) : string.Empty);

        /// <summary>Id of a sprite model ("original/fx-346" = sprite 346 of the effects bank).</summary>
        public static string SpriteModelId(int sprite) => Namespace + "/fx-" + sprite.ToString("000", CultureInfo.InvariantCulture);

        /// <summary>Path of a bank's mesh file, relative to the content root.</summary>
        public static string MeshFile(int bank) => MeshFolder + "/Bank" + bank.ToString(CultureInfo.InvariantCulture) + ".asset";

        /// <summary>Path of a world atlas's shade mask ("Art/Models/Atlases/0-0.mask.png", plan F19.4.3).</summary>
        public static string AtlasMaskFile(char letter) =>
            AtlasFolder + "/" + char.ToUpperInvariant(letter) + "-0" + ShadeMaskFiles.Suffix;

        /// <summary>Path of a world atlas ("Art/Models/Atlases/0-0.png": landscape letter, art set).</summary>
        public static string AtlasFile(char letter, int artSet) =>
            AtlasFolder + "/" + char.ToUpperInvariant(letter) + "-" + artSet.ToString(CultureInfo.InvariantCulture) + ".png";

        /// <summary>
        /// Plans the import of the given banks (key = k of the file names) and, when <paramref name="effects"/> (the sprite
        /// bank <c>hfx0-0.dat</c>) is given, of the scenery drawn as sprites. With <paramref name="shapes"/> (SHAPES.DAT) the
        /// building models get where they stand on their shape (<see cref="BuildingModelPlacement"/>).
        /// </summary>
        /// <exception cref="InvalidOperationException">The sprites do not fit the atlas's sprite area.</exception>
        public static ModelImportPlan Build(IReadOnlyDictionary<int, OriginalModelBank> banks, OriginalSpriteBank effects = null,
            OriginalShape[] shapes = null, IReadOnlyDictionary<int, OriginalMorphTable> morphs = null)
        {
            if (banks == null)
            {
                throw new ArgumentNullException(nameof(banks));
            }

            var plan = new ModelImportPlan { _shapes = shapes, _morphs = morphs };
            List<ModelBinding> spriteBindings = plan.PlanSprites(effects);
            var order = new List<int>(banks.Keys);
            order.Sort();
            var layeredOf = new Dictionary<int, bool[]>();
            foreach (int k in order)
            {
                OriginalModelBank bank = banks[k];
                var layered = new bool[bank.Count];
                for (int record = 0; record < bank.Count; record++)
                {
                    if (bank[record].IsEmpty)
                    {
                        continue;
                    }

                    layered[record] = ModelGeometry.HasTribeFaces(bank, record);
                    ModelFrames frames = plan.PlanFrames(k, bank, record);
                    int layers = layered[record] ? ModelBinding.TribeLayers : 1;
                    for (int layer = 0; layer < layers; layer++)
                    {
                        string id = ModelId(k, record, layer, layered[record]);
                        string name = MeshName(record, layer, layered[record]);
                        plan.Meshes.Add(new MeshJob(k, record, layer, id, name));
                        plan.Models.Add(new ModelDefinition(id, MeshFile(k) + "#" + name, null, null, frames));
                    }
                }

                layeredOf[k] = layered;
            }

            // The default set first: levels that name none use it.
            if (order.Remove(DefaultBank))
            {
                order.Insert(0, DefaultBank);
            }

            foreach (int k in order)
            {
                plan.Sets.Add(plan.BuildSet(k, banks, layeredOf, spriteBindings));
            }

            // The building models carry where they stand on their shape.
            for (int i = 0; i < plan.Models.Count; i++)
            {
                ModelDefinition model = plan.Models[i];
                if (plan._placements.TryGetValue(model.Id, out ModelPlacement placement))
                {
                    plan.Models[i] = new ModelDefinition(model.Id, model.Mesh, model.Sprite, placement, model.Frames);
                }
            }

            return plan;
        }

        /// <summary>Name of a keyframe mesh: the object's faces at a keyframe's points ("069-f070").</summary>
        public static string FrameMeshName(int record, int keyframe) =>
            record.ToString("000", CultureInfo.InvariantCulture) + "-f" + keyframe.ToString("000", CultureInfo.InvariantCulture);

        // The keyframes of an object its bank's morph table animates (one mesh each: its faces at the keyframe's points), or null.
        private ModelFrames PlanFrames(int k, OriginalModelBank bank, int record)
        {
            OriginalMorphTable.Slot slot = _morphs != null && _morphs.TryGetValue(k, out OriginalMorphTable table) ? table.Of(record) : null;
            if (slot == null)
            {
                return null;
            }

            for (int f = 0; f < slot.Keyframes.Count; f++)
            {
                int keyframe = slot.Keyframes[f];
                if (!Exists(bank, keyframe) || bank[keyframe].PointCount != bank[record].PointCount || slot.Steps[f] < 0)
                {
                    return null; // a slot this bank's objects do not fit
                }
            }

            var meshes = new string[slot.Keyframes.Count];
            var steps = new int[slot.Keyframes.Count];
            for (int f = 0; f < meshes.Length; f++)
            {
                int keyframe = slot.Keyframes[f];
                string name = FrameMeshName(record, keyframe);
                string mesh = MeshFile(k) + "#" + name;
                if (Array.IndexOf(meshes, mesh, 0, f) < 0) // an animation may come back to a keyframe
                {
                    Meshes.Add(new MeshJob(k, record, 0, Namespace + "/b" + k.ToString(CultureInfo.InvariantCulture) + "-" + name, name, keyframe));
                }

                meshes[f] = mesh;
                steps[f] = slot.Steps[f] + 1; // a keyframe spans steps + 1 frames
            }

            return new ModelFrames(meshes, steps);
        }

        // Packs the sprites in rows (shelves) from the top-left of the sprite area and binds their definitions; the
        // sprites are the same in every bank, so every set gets the same bindings.
        private List<ModelBinding> PlanSprites(OriginalSpriteBank effects)
        {
            var bindings = new List<ModelBinding>();
            var placed = new Dictionary<int, SpriteSlot>();
            int x = SpritesLeft;
            int y = SpritesTop;
            int shelf = 0;
            foreach ((string definition, int[] sprites, ModelChoiceRule choose) in ScenerySprites)
            {
                bool complete = effects != null;
                foreach (int sprite in sprites)
                {
                    complete &= effects != null && effects.Contains(sprite) && effects[sprite].Width > 0 && effects[sprite].Height > 0;
                }

                if (!complete)
                {
                    UnboundSprites.Add("scenery " + definition + " (sprites " + string.Join(", ", sprites) + (effects == null ? ", no effects bank)" : ")"));
                    continue;
                }

                var choices = new List<IReadOnlyList<string>>();
                foreach (int sprite in sprites)
                {
                    if (!placed.ContainsKey(sprite))
                    {
                        OriginalSprite image = effects[sprite];
                        if (x + image.Width > ModelGeometry.AtlasWidth)
                        {
                            x = SpritesLeft;
                            y += shelf + SpriteGap;
                            shelf = 0;
                        }

                        if (image.Width > ModelGeometry.AtlasWidth - SpritesLeft || y + image.Height > ModelGeometry.FlameTop)
                        {
                            throw new InvalidOperationException("sprite " + sprite + " (" + image.Width + " x " + image.Height + ") does not fit the atlas's sprite area");
                        }

                        var slot = new SpriteSlot(sprite, x, y, image.Width, image.Height);
                        placed[sprite] = slot;
                        Sprites.Add(slot);
                        // The original stands a sprite on its bottom centre: left = x - width / 2, top = y - height.
                        Models.Add(new ModelDefinition(SpriteModelId(sprite), null,
                            new ModelSprite(slot.X, slot.Y, slot.Width, slot.Height, slot.Width / 2, slot.Height)));
                        x += image.Width + SpriteGap;
                        shelf = Math.Max(shelf, image.Height);
                    }

                    choices.Add(new[] { SpriteModelId(sprite) });
                }

                bindings.Add(new ModelBinding(EntityKind.Scenery, definition, ModelBinding.AnyVariant, choices, choose));
            }

            return bindings;
        }

        private ModelSetDefinition BuildSet(int k, IReadOnlyDictionary<int, OriginalModelBank> banks, Dictionary<int, bool[]> layeredOf,
            List<ModelBinding> spriteBindings)
        {
            OriginalModelBank bank = banks[k];
            bool[] layered = layeredOf[k];
            var used = new bool[bank.Count];
            var bindings = new List<ModelBinding>();
            var unbound = new List<string>();
            foreach ((string definition, int record) in SceneryRecords)
            {
                if (!Exists(bank, record))
                {
                    if (Array.IndexOf(SharedScenery, definition) >= 0 && banks.TryGetValue(DefaultBank, out OriginalModelBank shared) && Exists(shared, record))
                    {
                        bindings.Add(new ModelBinding(EntityKind.Scenery, definition, ModelBinding.AnyVariant,
                            new List<IReadOnlyList<string>> { LayersOf(DefaultBank, record, layeredOf[DefaultBank]) }, ModelChoiceRule.Cell, FlamePhaseOf(definition)));
                        continue;
                    }

                    unbound.Add("scenery " + definition + " (record " + record + ")");
                    continue;
                }

                used[record] = true;
                SiteLookDefinition site = SiteLookOf(definition);
                var looks = new List<IReadOnlyList<string>> { LayersOf(k, record, layered) };
                if (site != null && site.Own(SiteLookDefinition.Worshipped).Choice == 1 && Exists(bank, WorshippedHeadRecord))
                {
                    used[WorshippedHeadRecord] = true;
                    looks.Add(LayersOf(k, WorshippedHeadRecord, layered));
                }

                bindings.Add(new ModelBinding(EntityKind.Scenery, definition, ModelBinding.AnyVariant, looks,
                    looks.Count > 1 ? ModelChoiceRule.Site : ModelChoiceRule.Cell, FlamePhaseOf(definition), site));
            }

            foreach ((string definition, int record, BuildingRule rule) in BuildingRecords)
            {
                var choices = new List<IReadOnlyList<string>>();
                bool complete = true;
                switch (rule)
                {
                    case BuildingRule.Single:
                        complete = Exists(bank, record);
                        if (complete)
                        {
                            used[record] = true;
                            choices.Add(LayersOf(k, record, layered));
                        }

                        break;
                    default:
                        // Each hut shape (or the one per-owner base) is a choice only when it has a record for every owner;
                        // a shape the bank lacks is skipped, and the building is unbound only when no shape is complete.
                        foreach (int first in rule == BuildingRule.Hut ? Bases(record) : (IEnumerable<int>)new[] { record })
                        {
                            int step = rule == BuildingRule.Hut ? 3 : 1;
                            bool shapeComplete = true;
                            for (int owner = 0; owner < ModelBinding.TribeLayers && shapeComplete; owner++)
                            {
                                shapeComplete = Exists(bank, first + (owner * step));
                            }

                            if (!shapeComplete)
                            {
                                continue;
                            }

                            // The new styles 5-8 (layers 4-7) when the bank holds all their records for the shape.
                            bool styled = true;
                            for (int owner = ModelBinding.TribeLayers; owner < ModelBinding.StyleLayers && styled; owner++)
                            {
                                styled = Exists(bank, OriginalBuildingModels.StyleRecord(first, owner));
                            }

                            var models = new string[styled ? ModelBinding.StyleLayers : ModelBinding.TribeLayers];
                            for (int owner = 0; owner < models.Length; owner++)
                            {
                                int r = OwnerRecord(first, step, owner);
                                used[r] = true;
                                models[owner] = ModelId(k, r, owner, layered[r]);
                            }

                            choices.Add(models);
                        }

                        complete = choices.Count > 0;
                        break;
                }

                if (!complete || choices.Count == 0)
                {
                    unbound.Add("building " + definition + " (record " + record + ", " + rule + ")");
                    continue;
                }

                NotePlacements(k, bank, layered, rule, record);
                bindings.Add(new ModelBinding(EntityKind.Building, definition, ModelBinding.AnyVariant, choices, ModelChoiceRule.Cell,
                    ModelFlamePhase.Shared, SiteLookOf(definition)));
            }

            foreach ((string definition, int record) in VehicleRecords)
            {
                if (!Exists(bank, record))
                {
                    unbound.Add("vehicle " + definition + " (record " + record + ")");
                    continue;
                }

                used[record] = true;
                bindings.Add(new ModelBinding(EntityKind.Vehicle, definition, ModelBinding.AnyVariant,
                    new[] { (IReadOnlyList<string>)LayersOf(k, record, layered) }));
            }

            foreach ((string definition, int[] poses) in UnitRecords)
            {
                OriginalMorphTable table = _morphs != null && _morphs.TryGetValue(k, out OriginalMorphTable t) ? t : null;
                bool complete = table != null;
                foreach (int record in poses)
                {
                    complete = complete && Exists(bank, record) && table.Of(record) != null;
                    if (complete)
                    {
                        foreach (int keyframe in table.Of(record).Keyframes)
                        {
                            complete = complete && Exists(bank, keyframe); // a bad morph slot leaves the unit unbound, not the import thrown
                        }
                    }
                }

                if (!complete)
                {
                    unbound.Add("unit " + definition + " (records " + string.Join(", ", poses) + ", animated)");
                    continue;
                }

                var choices = new List<IReadOnlyList<string>>();
                foreach (int record in poses)
                {
                    used[record] = true;
                    foreach (int keyframe in table.Of(record).Keyframes)
                    {
                        used[keyframe] = true;
                    }

                    choices.Add(LayersOf(k, record, layered));
                }

                bindings.Add(new ModelBinding(EntityKind.Unit, definition, ModelBinding.AnyVariant, choices, ModelChoiceRule.Pose));
            }

            bindings.AddRange(spriteBindings);
            var unclassified = new List<int>();
            for (int record = 0; record < bank.Count; record++)
            {
                if (!bank[record].IsEmpty && !used[record])
                {
                    unclassified.Add(record);
                }
            }

            Unclassified[k] = unclassified;
            Unbound[k] = unbound;
            return new ModelSetDefinition(SetId(k), bindings);
        }

        // Hut sizes 0-2 (hut, hut-2, hut-3) on each of the three shapes. Where each record of a building's models stands on its
        // shape, for every model id of the record.
        private void NotePlacements(int k, OriginalModelBank bank, bool[] layered, BuildingRule rule, int record)
        {
            var records = new List<int>();
            if (rule == BuildingRule.Single)
            {
                records.Add(record);
            }
            else
            {
                int step = rule == BuildingRule.Hut ? 3 : 1;
                foreach (int first in rule == BuildingRule.Hut ? Bases(record) : (IEnumerable<int>)new[] { record })
                {
                    for (int owner = 0; owner < ModelBinding.StyleLayers; owner++)
                    {
                        records.Add(OwnerRecord(first, step, owner));
                    }
                }
            }

            Span<int> offsets = stackalloc int[8];
            foreach (int r in records)
            {
                if (!Exists(bank, r) || !BuildingModelPlacement.TryOffsets(bank[r], _shapes, offsets))
                {
                    continue;
                }

                var placement = new ModelPlacement(offsets.ToArray());
                foreach (string id in LayersOf(k, r, layered))
                {
                    _placements[id] = placement;
                }
            }
        }

        // The record of owner layer `owner` (0-7) of a building whose layer-0 record is `first`: the original's layers step
        // through the bank, the new styles' records follow OriginalBuildingModels.StyleRecord.
        private static int OwnerRecord(int first, int step, int owner) =>
            owner < ModelBinding.TribeLayers ? first + (owner * step) : OriginalBuildingModels.StyleRecord(first, owner);

        private static IEnumerable<int> Bases(int size)
        {
            foreach (int hutBase in HutBases)
            {
                yield return hutBase + size;
            }
        }

        private static string[] LayersOf(int k, int record, bool[] layered)
        {
            if (!layered[record])
            {
                return new[] { ModelId(k, record, 0, false) };
            }

            var layers = new string[ModelBinding.TribeLayers];
            for (int layer = 0; layer < layers.Length; layer++)
            {
                layers[layer] = ModelId(k, record, layer, true);
            }

            return layers;
        }

        private static bool Exists(OriginalModelBank bank, int record) => record >= 0 && record < bank.Count && !bank[record].IsEmpty;
    }
}
