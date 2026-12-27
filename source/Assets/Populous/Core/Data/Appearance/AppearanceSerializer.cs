using System;
using System.Collections.Generic;
using System.Globalization;
using BinJson2;
using Populous.Core.Identity;
using Populous.Data.Content;
using Populous.Data.Levels;
using Populous.Data.Looks;

namespace Populous.Data.Appearance
{
    /// <summary>
    /// The appearance manifests ⇄ BinJson2 DOM ⇄ indented JSON (the source in the repository, and what mods ship) or the binary
    /// <c>.bjson</c> container (what the base game loads). Formats <c>populous.appearance.tribes</c> (kind "PATR", version 2
    /// since plan F19.4: each tribe's default colour, shaman and building style), <c>populous.appearance.people</c> (kind
    /// "PAPE") and <c>populous.appearance.models</c> (kind "PAMO"), version 1 (people version 2 since F19.4.3: a sheet and
    /// shade mask per clip).
    /// </summary>
    public static class AppearanceSerializer
    {
        /// <summary>Layout version written by this build.</summary>
        public const int FormatVersion = 1;

        /// <summary>Layout version of <c>people.json</c> written by this build (2: one sheet + shade mask per clip, plan F19.4.3).</summary>
        public const int PeopleFormatVersion = 2;

        /// <summary>Layout version of <c>tribes.json</c> written by this build (2: default looks, plan F19.4).</summary>
        public const int TribesFormatVersion = 2;

        /// <summary>Format name of <c>tribes.json</c>.</summary>
        public const string TribesFormat = "populous.appearance.tribes";

        /// <summary>Format name of <c>people.json</c>.</summary>
        public const string PeopleFormat = "populous.appearance.people";

        /// <summary>Format name of <c>models.json</c>.</summary>
        public const string ModelsFormat = "populous.appearance.models";

        /// <summary>FourCC of the baked models manifest.</summary>
        public static readonly BJFourCC ModelsKind = new BJFourCC("PAMO");

        /// <summary>FourCC of the baked tribes manifest.</summary>
        public static readonly BJFourCC TribesKind = new BJFourCC("PATR");

        /// <summary>FourCC of the baked people manifest.</summary>
        public static readonly BJFourCC PeopleKind = new BJFourCC("PAPE");

        private static readonly string[] TribesRootKeys = { ContentDocument.FormatKey, ContentDocument.VersionKey, "tribes" };
        private static readonly string[] TribeKeys = { "tribe", "colour", "shaman", "buildingStyle" };
        private static readonly string[] PeopleRootKeys =
        {
            ContentDocument.FormatKey, ContentDocument.VersionKey, "cellWorldHeightMilli", "looks", "units", "poseClips",
        };

        private static readonly string[] LookKeys = { "id", "clips" };
        private static readonly string[] ClipKeys = { "name", "framesPerDirection", "turnsPerFrame", "loops", "cell", "pivot", "sheet", "mask" };
        private static readonly string[] UnitKeys = { "unit", "look" };
        private static readonly string[] ModelsRootKeys = { ContentDocument.FormatKey, ContentDocument.VersionKey, "models", "sets", "atlases", "flameFrames" };
        private static readonly string[] ModelKeys = { "id", "mesh", "sprite", "placement", "frames" };
        private static readonly string[] FramesKeys = { "meshes", "steps" };
        private static readonly string[] SpriteKeys = { "x", "y", "w", "h", "pivotX", "pivotY" };
        private static readonly string[] SetKeys = { "id", "bindings" };
        private static readonly string[] BindingKeys = { "kind", "def", "variant", "choose", "flamePhase", "site", "models" };
        private static readonly string[] SiteKeys = { "idle", "active", "worshipped", "lit", "loopSound", "fps", "door" };
        private static readonly string[] SiteRuleKeys = { "anim", "frame", "choice" };
        private static readonly string[] SiteDoorKeys = { "shut", "open", "closed", "frames", "fps" };
        private static readonly string[] AtlasKeys = { "world", "artSets", "mask" };

        // ---- tribes ----

        /// <summary>The DOM of a tribes manifest.</summary>
        public static BJObject ToDom(TribesAppearance value)
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            BJObject root = ContentDocument.NewRoot(TribesFormat, TribesFormatVersion);
            var tribes = new BJArray(value.Tribes.Count);
            for (int i = 0; i < value.Tribes.Count; i++)
            {
                TribeAppearanceDefinition tribe = value.Tribes[i];
                var dom = new BJObject();
                dom.Add("tribe", (int)tribe.Tribe.Raw);
                dom.Add("colour", tribe.DefaultLook.ColourId);
                dom.Add("shaman", tribe.DefaultLook.ShamanDesign);
                dom.Add("buildingStyle", tribe.DefaultLook.BuildingStyle);
                tribes.Add(dom);
            }

            root.Add("tribes", tribes);
            return root;
        }

        /// <summary>Reads a tribes manifest from its DOM.</summary>
        /// <exception cref="ContentFormatException">Anything invalid; the path names the field.</exception>
        public static TribesAppearance TribesFromDom(BJObject root, ContentTrust trust)
        {
            if (root == null)
            {
                throw new ArgumentNullException(nameof(root));
            }

            if (ContentDocument.ReadVersion(root, TribesFormat, TribesFormatVersion) < TribesFormatVersion)
            {
                throw new ContentFormatException(ContentDocument.VersionKey, "tribes.json version 1 (art sets) is no longer read: "
                    + "regenerate it (version 2 lists each tribe's colour, shaman and building style)");
            }

            DomFields.CheckKeys(root, string.Empty, trust, TribesRootKeys);
            BJArray array = DomFields.RequiredArray(root, "tribes", string.Empty);
            var tribes = new TribeAppearanceDefinition[array.Count];
            for (int i = 0; i < tribes.Length; i++)
            {
                string path = DomFields.Index("tribes", i);
                BJObject dom = DomFields.AsObject(array[i], path);
                DomFields.CheckKeys(dom, path, trust, TribeKeys);
                int raw = DomFields.RequiredInt(dom, "tribe", path, 1, TribeId.MaxTribes);
                tribes[i] = Wrap(path, () => new TribeAppearanceDefinition(
                    TribeId.FromRaw(raw),
                    new TribeLook(
                        DomFields.RequiredString(dom, "colour", path),
                        DomFields.RequiredInt(dom, "shaman", path, 1, TribeLook.ShamanDesigns),
                        DomFields.RequiredInt(dom, "buildingStyle", path, 1, TribeLook.BuildingStyles))));
            }

            return Wrap("tribes", () => new TribesAppearance(tribes));
        }

        /// <summary>Indented JSON.</summary>
        public static string ToJson(TribesAppearance value) => ContentJson.Write(ToDom(value));

        /// <summary>Reads a tribes manifest from JSON.</summary>
        public static TribesAppearance TribesFromJson(string json, ContentTrust trust) => TribesFromDom(ContentJson.Read(json, trust), trust);

        /// <summary>The baked <c>.bjson</c> file.</summary>
        public static byte[] ToBinary(TribesAppearance value) => ContentContainer.Encode(ToDom(value), TribesKind, TribesFormatVersion);

        /// <summary>Reads a baked tribes manifest.</summary>
        public static TribesAppearance TribesFromBinary(ReadOnlySpan<byte> file, ContentTrust trust) =>
            TribesFromDom(ContentContainer.Decode(file, TribesKind, trust), trust);

        // ---- people ----

        /// <summary>The DOM of a people manifest.</summary>
        public static BJObject ToDom(PeopleAppearance value)
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            BJObject root = ContentDocument.NewRoot(PeopleFormat, PeopleFormatVersion);
            root.Add("cellWorldHeightMilli", value.CellWorldHeightMilli);
            var looks = new BJArray(value.Looks.Count);
            for (int i = 0; i < value.Looks.Count; i++)
            {
                PersonLookDefinition look = value.Looks[i];
                var lookDom = new BJObject();
                lookDom.Add("id", look.Id);
                var clips = new BJArray(look.Clips.Count);
                for (int c = 0; c < look.Clips.Count; c++)
                {
                    PersonClipDefinition clip = look.Clips[c];
                    var dom = new BJObject();
                    dom.Add("name", clip.Name);
                    dom.Add("framesPerDirection", clip.FramesPerDirection);
                    dom.Add("turnsPerFrame", clip.TurnsPerFrame);
                    dom.Add("loops", clip.Loops);
                    dom.Add("cell", Pair(clip.CellWidth, clip.CellHeight));
                    dom.Add("pivot", Pair(clip.PivotX, clip.PivotY));
                    dom.Add("sheet", clip.Sheet);
                    if (clip.Mask != null)
                    {
                        dom.Add("mask", clip.Mask);
                    }

                    clips.Add(dom);
                }

                lookDom.Add("clips", clips);
                looks.Add(lookDom);
            }

            root.Add("looks", looks);
            var units = new BJArray(value.Units.Count);
            for (int i = 0; i < value.Units.Count; i++)
            {
                var dom = new BJObject();
                dom.Add("unit", value.Units[i].UnitId);
                dom.Add("look", value.Units[i].LookId);
                units.Add(dom);
            }

            root.Add("units", units);
            var poseClips = new BJArray(value.PoseClips.Count);
            foreach (PoseClipDefinition row in value.PoseClips)
            {
                var dom = new BJObject();
                dom.Add("pose", row.Pose);
                dom.Add("clip", row.Clip);
                if (row.Carrying != null)
                {
                    dom.Add("carrying", row.Carrying);
                }

                if (row.Fallback != null)
                {
                    dom.Add("fallback", row.Fallback);
                }

                if (row.HoldTurns > 0 || row.HoldRandomTurns > 0)
                {
                    dom.Add("holdTurns", row.HoldTurns);
                    dom.Add("holdRandomTurns", row.HoldRandomTurns);
                }

                if (row.Once)
                {
                    dom.Add("once", true);
                }

                if (row.Still)
                {
                    dom.Add("still", true);
                }

                poseClips.Add(dom);
            }

            root.Add("poseClips", poseClips);
            return root;
        }

        private static readonly string[] PoseClipKeys = { "pose", "clip", "carrying", "fallback", "holdTurns", "holdRandomTurns", "once", "still" };

        /// <summary>Reads a people manifest from its DOM.</summary>
        /// <exception cref="ContentFormatException">Anything invalid; the path names the field.</exception>
        public static PeopleAppearance PeopleFromDom(BJObject root, ContentTrust trust)
        {
            if (root == null)
            {
                throw new ArgumentNullException(nameof(root));
            }

            if (ContentDocument.ReadVersion(root, PeopleFormat, PeopleFormatVersion) < PeopleFormatVersion)
            {
                throw new ContentFormatException(ContentDocument.VersionKey, "people.json version 1 (a sheet per tribe) is no longer read: "
                    + "regenerate it with Populous > Import > People (version 2: one sheet and shade mask per clip)");
            }

            DomFields.CheckKeys(root, string.Empty, trust, PeopleRootKeys);
            int height = DomFields.OptionalInt(root, "cellWorldHeightMilli", string.Empty, 0, 0, int.MaxValue);

            BJArray looksDom = DomFields.RequiredArray(root, "looks", string.Empty);
            var looks = new PersonLookDefinition[looksDom.Count];
            for (int i = 0; i < looks.Length; i++)
            {
                string path = DomFields.Index("looks", i);
                BJObject lookDom = DomFields.AsObject(looksDom[i], path);
                DomFields.CheckKeys(lookDom, path, trust, LookKeys);
                string clipsPath = DomFields.Path(path, "clips");
                BJArray clipsDom = DomFields.RequiredArray(lookDom, "clips", path);
                var clips = new PersonClipDefinition[clipsDom.Count];
                for (int c = 0; c < clips.Length; c++)
                {
                    string clipPath = DomFields.Index(clipsPath, c);
                    BJObject dom = DomFields.AsObject(clipsDom[c], clipPath);
                    DomFields.CheckKeys(dom, clipPath, trust, ClipKeys);
                    (int cellWidth, int cellHeight) = ReadPair(dom, "cell", clipPath);
                    (int pivotX, int pivotY) = ReadPair(dom, "pivot", clipPath);
                    clips[c] = Wrap(clipPath, () => new PersonClipDefinition(
                        DomFields.RequiredString(dom, "name", clipPath),
                        DomFields.RequiredInt(dom, "framesPerDirection", clipPath),
                        DomFields.OptionalInt(dom, "turnsPerFrame", clipPath, 1),
                        DomFields.OptionalBool(dom, "loops", clipPath, true),
                        cellWidth, cellHeight, pivotX, pivotY,
                        DomFields.RequiredString(dom, "sheet", clipPath),
                        DomFields.OptionalString(dom, "mask", clipPath, null)));
                }

                looks[i] = Wrap(path, () => new PersonLookDefinition(DomFields.RequiredString(lookDom, "id", path), clips));
            }

            BJArray unitsDom = DomFields.OptionalArray(root, "units", string.Empty);
            var units = new UnitLookBinding[unitsDom?.Count ?? 0];
            for (int i = 0; i < units.Length; i++)
            {
                string path = DomFields.Index("units", i);
                BJObject dom = DomFields.AsObject(unitsDom[i], path);
                DomFields.CheckKeys(dom, path, trust, UnitKeys);
                units[i] = Wrap(path, () => new UnitLookBinding(
                    DomFields.RequiredString(dom, "unit", path), DomFields.RequiredString(dom, "look", path)));
            }

            PoseClipDefinition[] poseClips = PoseClipsFromDom(root, trust);

            return Wrap(string.Empty, () => new PeopleAppearance(height, looks, units, poseClips));
        }

        /// <summary>
        /// The <c>poseClips</c> rows of a people manifest of any version (null when it has none): the hand-written part the
        /// people importer keeps when it writes the manifest again.
        /// </summary>
        public static PoseClipDefinition[] PoseClipsFromJson(string json, ContentTrust trust) =>
            PoseClipsFromDom(ContentJson.Read(json, trust), trust);

        private static PoseClipDefinition[] PoseClipsFromDom(BJObject root, ContentTrust trust)
        {
            BJArray posesDom = DomFields.OptionalArray(root, "poseClips", string.Empty);
            PoseClipDefinition[] poseClips = null;
            if (posesDom != null)
            {
                poseClips = new PoseClipDefinition[posesDom.Count];
                for (int i = 0; i < poseClips.Length; i++)
                {
                    string path = DomFields.Index("poseClips", i);
                    BJObject dom = DomFields.AsObject(posesDom[i], path);
                    DomFields.CheckKeys(dom, path, trust, PoseClipKeys);
                    poseClips[i] = Wrap(path, () => new PoseClipDefinition(DomFields.RequiredString(dom, "pose", path),
                        DomFields.RequiredString(dom, "clip", path), DomFields.OptionalString(dom, "carrying", path, null),
                        DomFields.OptionalString(dom, "fallback", path, null),
                        DomFields.OptionalInt(dom, "holdTurns", path, 0, 0, ushort.MaxValue),
                        DomFields.OptionalInt(dom, "holdRandomTurns", path, 0, 0, ushort.MaxValue),
                        DomFields.OptionalBool(dom, "once", path, false), DomFields.OptionalBool(dom, "still", path, false)));
                }
            }

            return poseClips;
        }

        /// <summary>Indented JSON.</summary>
        public static string ToJson(PeopleAppearance value) => ContentJson.Write(ToDom(value));

        /// <summary>Reads a people manifest from JSON.</summary>
        public static PeopleAppearance PeopleFromJson(string json, ContentTrust trust) => PeopleFromDom(ContentJson.Read(json, trust), trust);

        /// <summary>The baked <c>.bjson</c> file.</summary>
        public static byte[] ToBinary(PeopleAppearance value) => ContentContainer.Encode(ToDom(value), PeopleKind, PeopleFormatVersion);

        /// <summary>Reads a baked people manifest.</summary>
        public static PeopleAppearance PeopleFromBinary(ReadOnlySpan<byte> file, ContentTrust trust) =>
            PeopleFromDom(ContentContainer.Decode(file, PeopleKind, trust), trust);

        // ---- models ----

        /// <summary>JSON name of a choice rule ("cell", "position").</summary>
        public static string ChoiceRuleName(ModelChoiceRule rule) =>
            rule == ModelChoiceRule.Position ? "position" : rule == ModelChoiceRule.Pose ? "pose" : rule == ModelChoiceRule.Site ? "site" : "cell";

        private static ModelChoiceRule ParseChoiceRule(string name, string path)
        {
            switch (name)
            {
                case "cell":
                    return ModelChoiceRule.Cell;
                case "position":
                    return ModelChoiceRule.Position;
                case "pose":
                    return ModelChoiceRule.Pose;
                case "site":
                    return ModelChoiceRule.Site;
                default:
                    throw new ContentFormatException(path, "unknown choice rule \"" + name + "\" (\"cell\", \"position\", \"pose\" or \"site\")");
            }
        }

        /// <summary>JSON name of a site animation ("none", "hold", "play-to", "loop").</summary>
        public static string SiteAnimationName(SiteAnimation animation) =>
            animation == SiteAnimation.Hold ? "hold" : animation == SiteAnimation.PlayTo ? "play-to" : animation == SiteAnimation.Loop ? "loop" : "none";

        private static SiteAnimation ParseSiteAnimation(string name, string path)
        {
            switch (name)
            {
                case "none":
                    return SiteAnimation.None;
                case "hold":
                    return SiteAnimation.Hold;
                case "play-to":
                    return SiteAnimation.PlayTo;
                case "loop":
                    return SiteAnimation.Loop;
                default:
                    throw new ContentFormatException(path, "unknown site animation \"" + name + "\" (\"none\", \"hold\", \"play-to\" or \"loop\")");
            }
        }

        // The DOM of a binding's site look: the states it names, the loop sound when there is one, the door when it has one.
        private static BJObject SiteToDom(SiteLookDefinition site)
        {
            var dom = new BJObject();
            for (int state = 0; state < SiteLookDefinition.States; state++)
            {
                SiteFrameRule rule = site.Own(state);
                if (!rule.IsSet)
                {
                    continue;
                }

                var ruleDom = new BJObject();
                ruleDom.Add("anim", SiteAnimationName(rule.Animation));
                if (rule.Animation == SiteAnimation.Hold || rule.Animation == SiteAnimation.PlayTo)
                {
                    ruleDom.Add("frame", rule.Frame);
                }

                if (rule.Choice != 0)
                {
                    ruleDom.Add("choice", rule.Choice);
                }

                dom.Add(SiteLookDefinition.StateNames[state], ruleDom);
            }

            if (site.LoopSound != null)
            {
                dom.Add("loopSound", site.LoopSound);
            }

            if (site.Fps > 0)
            {
                dom.Add("fps", site.Fps);
            }

            if (site.Door.IsSet)
            {
                var door = new BJObject();
                door.Add("shut", site.Door.Shut);
                door.Add("open", site.Door.Open);
                door.Add("closed", site.Door.Closed);
                door.Add("frames", site.Door.Frames);
                if (site.Door.Fps > 0)
                {
                    door.Add("fps", site.Door.Fps);
                }

                dom.Add("door", door);
            }

            return dom;
        }

        private static SiteLookDefinition SiteFromDom(BJObject dom, string path, ContentTrust trust)
        {
            DomFields.CheckKeys(dom, path, trust, SiteKeys);
            var rules = new SiteFrameRule[SiteLookDefinition.States];
            for (int state = 0; state < rules.Length; state++)
            {
                string rulePath = DomFields.Path(path, SiteLookDefinition.StateNames[state]);
                BJObject ruleDom = DomFields.OptionalObject(dom, SiteLookDefinition.StateNames[state], path);
                if (ruleDom == null)
                {
                    continue;
                }

                DomFields.CheckKeys(ruleDom, rulePath, trust, SiteRuleKeys);
                SiteAnimation animation = ParseSiteAnimation(DomFields.OptionalString(ruleDom, "anim", rulePath, "none"), DomFields.Path(rulePath, "anim"));
                int frame = DomFields.OptionalInt(ruleDom, "frame", rulePath, 0, 0, SiteFrameRule.MaxFrame);
                int choice = DomFields.OptionalInt(ruleDom, "choice", rulePath, 0, 0, SiteFrameRule.MaxChoice);
                rules[state] = new SiteFrameRule(animation, frame, choice);
            }

            SiteDoorFrames door = default;
            string doorPath = DomFields.Path(path, "door");
            BJObject doorDom = DomFields.OptionalObject(dom, "door", path);
            if (doorDom != null)
            {
                DomFields.CheckKeys(doorDom, doorPath, trust, SiteDoorKeys);
                door = Wrap(doorPath, () => new SiteDoorFrames(
                    DomFields.RequiredInt(doorDom, "shut", doorPath, 0, SiteDoorFrames.MaxKeyframe),
                    DomFields.RequiredInt(doorDom, "open", doorPath, 0, SiteDoorFrames.MaxKeyframe),
                    DomFields.RequiredInt(doorDom, "closed", doorPath, 0, SiteDoorFrames.MaxKeyframe),
                    DomFields.RequiredInt(doorDom, "frames", doorPath, 1, SiteDoorFrames.MaxFrames),
                    DomFields.OptionalInt(doorDom, "fps", doorPath, 0, 0, SiteLookDefinition.MaxFps)));
            }

            string sound = DomFields.OptionalString(dom, "loopSound", path, null);
            int fps = DomFields.OptionalInt(dom, "fps", path, 0, 0, SiteLookDefinition.MaxFps);
            return Wrap(path, () => new SiteLookDefinition(rules, sound, door, fps));
        }

        /// <summary>JSON name of a flame phase ("shared", "per-entity").</summary>
        public static string FlamePhaseName(ModelFlamePhase phase) => phase == ModelFlamePhase.PerEntity ? "per-entity" : "shared";

        private static ModelFlamePhase ParseFlamePhase(string name, string path)
        {
            switch (name)
            {
                case "shared":
                    return ModelFlamePhase.Shared;
                case "per-entity":
                    return ModelFlamePhase.PerEntity;
                default:
                    throw new ContentFormatException(path, "unknown flame phase \"" + name + "\" (\"shared\" or \"per-entity\")");
            }
        }

        /// <summary>The DOM of a models manifest.</summary>
        public static BJObject ToDom(ModelsAppearance value)
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            BJObject root = ContentDocument.NewRoot(ModelsFormat, FormatVersion);
            var models = new BJArray(value.Models.Count);
            foreach (ModelDefinition model in value.Models)
            {
                var dom = new BJObject();
                dom.Add("id", model.Id);
                if (model.IsSprite)
                {
                    ModelSprite sprite = model.Sprite;
                    var spriteDom = new BJObject();
                    spriteDom.Add("x", sprite.X);
                    spriteDom.Add("y", sprite.Y);
                    spriteDom.Add("w", sprite.Width);
                    spriteDom.Add("h", sprite.Height);
                    spriteDom.Add("pivotX", sprite.PivotX);
                    spriteDom.Add("pivotY", sprite.PivotY);
                    dom.Add("sprite", spriteDom);
                }
                else
                {
                    dom.Add("mesh", model.Mesh);
                }

                if (model.Placement != null)
                {
                    var placement = new BJArray(8);
                    for (int q = 0; q < 4; q++)
                    {
                        placement.Add(model.Placement.X(q));
                        placement.Add(model.Placement.Z(q));
                    }

                    dom.Add("placement", placement);
                }

                if (model.Frames != null)
                {
                    var framesDom = new BJObject();
                    var meshes = new BJArray(model.Frames.Count);
                    var steps = new BJArray(model.Frames.Count);
                    for (int f = 0; f < model.Frames.Count; f++)
                    {
                        meshes.Add(model.Frames.Mesh(f));
                        steps.Add(model.Frames.Steps(f));
                    }

                    framesDom.Add("meshes", meshes);
                    framesDom.Add("steps", steps);
                    dom.Add("frames", framesDom);
                }

                models.Add(dom);
            }

            root.Add("models", models);
            var sets = new BJArray(value.Sets.Count);
            foreach (ModelSetDefinition set in value.Sets)
            {
                var setDom = new BJObject();
                setDom.Add("id", set.Id);
                var bindings = new BJArray(set.Bindings.Count);
                foreach (ModelBinding binding in set.Bindings)
                {
                    var dom = new BJObject();
                    dom.Add("kind", LevelSerializer.KindName(binding.Kind));
                    dom.Add("def", binding.DefinitionId);
                    if (binding.Variant != ModelBinding.AnyVariant)
                    {
                        dom.Add("variant", binding.Variant);
                    }

                    if (binding.Choose != ModelChoiceRule.Cell)
                    {
                        dom.Add("choose", ChoiceRuleName(binding.Choose));
                    }

                    if (binding.FlamePhase != ModelFlamePhase.Shared)
                    {
                        dom.Add("flamePhase", FlamePhaseName(binding.FlamePhase));
                    }

                    if (binding.Site != null)
                    {
                        dom.Add("site", SiteToDom(binding.Site));
                    }

                    var choices = new BJArray(binding.ChoiceCount);
                    for (int c = 0; c < binding.ChoiceCount; c++)
                    {
                        IReadOnlyList<string> layers = binding.Choice(c);
                        var layersDom = new BJArray(layers.Count);
                        foreach (string model in layers)
                        {
                            layersDom.Add(model);
                        }

                        choices.Add(layersDom);
                    }

                    dom.Add("models", choices);
                    bindings.Add(dom);
                }

                setDom.Add("bindings", bindings);
                sets.Add(setDom);
            }

            root.Add("sets", sets);
            var atlases = new BJArray(value.Atlases.Count);
            foreach (WorldModelAtlas atlas in value.Atlases)
            {
                var dom = new BJObject();
                dom.Add("world", atlas.WorldId);
                var paths = new BJArray(atlas.ArtSets.Count);
                foreach (string path in atlas.ArtSets)
                {
                    paths.Add(path);
                }

                dom.Add("artSets", paths);
                if (atlas.Mask != null)
                {
                    dom.Add("mask", atlas.Mask);
                }

                atlases.Add(dom);
            }

            root.Add("atlases", atlases);
            if (value.FlameFrames > 0)
            {
                root.Add("flameFrames", value.FlameFrames);
            }

            return root;
        }

        /// <summary>Reads a models manifest from its DOM.</summary>
        /// <exception cref="ContentFormatException">Anything invalid; the path names the field.</exception>
        public static ModelsAppearance ModelsFromDom(BJObject root, ContentTrust trust)
        {
            if (root == null)
            {
                throw new ArgumentNullException(nameof(root));
            }

            ContentDocument.ReadVersion(root, ModelsFormat, FormatVersion);
            DomFields.CheckKeys(root, string.Empty, trust, ModelsRootKeys);

            BJArray modelsDom = DomFields.RequiredArray(root, "models", string.Empty);
            var models = new ModelDefinition[modelsDom.Count];
            for (int i = 0; i < models.Length; i++)
            {
                string path = DomFields.Index("models", i);
                BJObject dom = DomFields.AsObject(modelsDom[i], path);
                DomFields.CheckKeys(dom, path, trust, ModelKeys);
                BJObject spriteDom = DomFields.OptionalObject(dom, "sprite", path);
                string mesh = DomFields.OptionalString(dom, "mesh", path, null);
                ModelSprite sprite = null;
                if (spriteDom != null)
                {
                    string spritePath = DomFields.Path(path, "sprite");
                    DomFields.CheckKeys(spriteDom, spritePath, trust, SpriteKeys);
                    sprite = Wrap(spritePath, () => new ModelSprite(
                        DomFields.RequiredInt(spriteDom, "x", spritePath), DomFields.RequiredInt(spriteDom, "y", spritePath),
                        DomFields.RequiredInt(spriteDom, "w", spritePath), DomFields.RequiredInt(spriteDom, "h", spritePath),
                        DomFields.RequiredInt(spriteDom, "pivotX", spritePath), DomFields.RequiredInt(spriteDom, "pivotY", spritePath)));
                }

                ModelPlacement placement = null;
                BJArray placementDom = DomFields.OptionalArray(dom, "placement", path);
                if (placementDom != null)
                {
                    string placementPath = DomFields.Path(path, "placement");
                    var offsets = new int[placementDom.Count];
                    for (int v = 0; v < offsets.Length; v++)
                    {
                        offsets[v] = DomFields.AsInt(placementDom[v], DomFields.Index(placementPath, v));
                    }

                    placement = Wrap(placementPath, () => new ModelPlacement(offsets));
                }

                ModelFrames frames = null;
                BJObject framesDom = DomFields.OptionalObject(dom, "frames", path);
                if (framesDom != null)
                {
                    string framesPath = DomFields.Path(path, "frames");
                    DomFields.CheckKeys(framesDom, framesPath, trust, FramesKeys);
                    BJArray meshesDom = DomFields.RequiredArray(framesDom, "meshes", framesPath);
                    BJArray stepsDom = DomFields.RequiredArray(framesDom, "steps", framesPath);
                    var meshes = new string[meshesDom.Count];
                    var steps = new int[stepsDom.Count];
                    for (int f = 0; f < meshes.Length; f++)
                    {
                        meshes[f] = DomFields.AsString(meshesDom[f], DomFields.Index(DomFields.Path(framesPath, "meshes"), f));
                    }

                    for (int f = 0; f < steps.Length; f++)
                    {
                        steps[f] = DomFields.AsInt(stepsDom[f], DomFields.Index(DomFields.Path(framesPath, "steps"), f));
                    }

                    frames = Wrap(framesPath, () => new ModelFrames(meshes, steps));
                }

                models[i] = Wrap(path, () => new ModelDefinition(DomFields.RequiredString(dom, "id", path), mesh, sprite, placement, frames));
            }

            BJArray setsDom = DomFields.RequiredArray(root, "sets", string.Empty);
            var sets = new ModelSetDefinition[setsDom.Count];
            for (int i = 0; i < sets.Length; i++)
            {
                string path = DomFields.Index("sets", i);
                BJObject setDom = DomFields.AsObject(setsDom[i], path);
                DomFields.CheckKeys(setDom, path, trust, SetKeys);
                string bindingsPath = DomFields.Path(path, "bindings");
                BJArray bindingsDom = DomFields.RequiredArray(setDom, "bindings", path);
                var bindings = new ModelBinding[bindingsDom.Count];
                for (int b = 0; b < bindings.Length; b++)
                {
                    string bindingPath = DomFields.Index(bindingsPath, b);
                    BJObject dom = DomFields.AsObject(bindingsDom[b], bindingPath);
                    DomFields.CheckKeys(dom, bindingPath, trust, BindingKeys);
                    EntityKind kind = LevelSerializer.ParseKind(DomFields.RequiredString(dom, "kind", bindingPath), DomFields.Path(bindingPath, "kind"));
                    string choicesPath = DomFields.Path(bindingPath, "models");
                    BJArray choicesDom = DomFields.RequiredArray(dom, "models", bindingPath);
                    var choices = new string[choicesDom.Count][];
                    for (int c = 0; c < choices.Length; c++)
                    {
                        string choicePath = DomFields.Index(choicesPath, c);
                        BJArray layersDom = DomFields.AsArray(choicesDom[c], choicePath);
                        choices[c] = new string[layersDom.Count];
                        for (int l = 0; l < layersDom.Count; l++)
                        {
                            choices[c][l] = DomFields.AsString(layersDom[l], DomFields.Index(choicePath, l));
                        }
                    }

                    BJObject siteDom = DomFields.OptionalObject(dom, "site", bindingPath);
                    SiteLookDefinition site = siteDom != null ? SiteFromDom(siteDom, DomFields.Path(bindingPath, "site"), trust) : null;
                    bindings[b] = Wrap(bindingPath, () => new ModelBinding(kind, DomFields.RequiredString(dom, "def", bindingPath),
                        DomFields.OptionalInt(dom, "variant", bindingPath, ModelBinding.AnyVariant), choices,
                        ParseChoiceRule(DomFields.OptionalString(dom, "choose", bindingPath, "cell"), DomFields.Path(bindingPath, "choose")),
                        ParseFlamePhase(DomFields.OptionalString(dom, "flamePhase", bindingPath, "shared"), DomFields.Path(bindingPath, "flamePhase")), site));
                }

                sets[i] = Wrap(path, () => new ModelSetDefinition(DomFields.RequiredString(setDom, "id", path), bindings));
            }

            BJArray atlasesDom = DomFields.OptionalArray(root, "atlases", string.Empty);
            var atlases = new WorldModelAtlas[atlasesDom?.Count ?? 0];
            for (int i = 0; i < atlases.Length; i++)
            {
                string path = DomFields.Index("atlases", i);
                BJObject dom = DomFields.AsObject(atlasesDom[i], path);
                DomFields.CheckKeys(dom, path, trust, AtlasKeys);
                string artPath = DomFields.Path(path, "artSets");
                BJArray artDom = DomFields.RequiredArray(dom, "artSets", path);
                var art = new string[artDom.Count];
                for (int a = 0; a < art.Length; a++)
                {
                    art[a] = DomFields.AsString(artDom[a], DomFields.Index(artPath, a));
                }

                atlases[i] = Wrap(path, () => new WorldModelAtlas(DomFields.RequiredString(dom, "world", path), art,
                    DomFields.OptionalString(dom, "mask", path, null)));
            }

            int flameFrames = DomFields.OptionalInt(root, "flameFrames", string.Empty, 0, 0, ModelsAppearance.MaxFlameFrames);
            return Wrap(string.Empty, () => new ModelsAppearance(models, sets, atlases, flameFrames));
        }

        /// <summary>Indented JSON.</summary>
        public static string ToJson(ModelsAppearance value) => ContentJson.Write(ToDom(value));

        /// <summary>Reads a models manifest from JSON.</summary>
        public static ModelsAppearance ModelsFromJson(string json, ContentTrust trust) => ModelsFromDom(ContentJson.Read(json, trust), trust);

        /// <summary>The baked <c>.bjson</c> file.</summary>
        public static byte[] ToBinary(ModelsAppearance value) => ContentContainer.Encode(ToDom(value), ModelsKind, FormatVersion);

        /// <summary>Reads a baked models manifest.</summary>
        public static ModelsAppearance ModelsFromBinary(ReadOnlySpan<byte> file, ContentTrust trust) =>
            ModelsFromDom(ContentContainer.Decode(file, ModelsKind, trust), trust);

        // ---- helpers ----

        /// <summary>"#RRGGBB" (upper case).</summary>
        public static string ColourText(uint rgb) => "#" + rgb.ToString("X6", CultureInfo.InvariantCulture);

        /// <summary>Parses "#RRGGBB".</summary>
        /// <exception cref="ContentFormatException">Not "#" and six hex digits.</exception>
        public static uint ParseColour(string text, string path)
        {
            if (text == null || text.Length != 7 || text[0] != '#'
                || !uint.TryParse(text.Substring(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint rgb))
            {
                throw new ContentFormatException(path, "expected a colour \"#RRGGBB\", got \"" + text + "\"");
            }

            return rgb;
        }

        private static BJArray Pair(int a, int b)
        {
            var array = new BJArray(2);
            array.Add(a);
            array.Add(b);
            return array;
        }

        private static (int, int) ReadPair(BJObject dom, string key, string path)
        {
            string fieldPath = DomFields.Path(path, key);
            BJArray array = DomFields.RequiredArray(dom, key, path);
            if (array.Count != 2)
            {
                throw new ContentFormatException(fieldPath, "expected two numbers");
            }

            return (DomFields.AsInt(array[0], DomFields.Index(fieldPath, 0)), DomFields.AsInt(array[1], DomFields.Index(fieldPath, 1)));
        }

        private static T Wrap<T>(string path, Func<T> build)
        {
            try
            {
                return build();
            }
            catch (ArgumentException e)
            {
                throw new ContentFormatException(path, e.Message, e);
            }
        }
    }
}
