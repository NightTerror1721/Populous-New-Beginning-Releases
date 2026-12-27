namespace Populous.Formats.Import
{
    /// <summary>
    /// Our definition id for each model number of the original (<c>M_PERSON_*</c>, <c>M_BUILDING_*</c>, <c>M_SPELL_*</c>…,
    /// values from the modern patch's Script4 definitions). It is the single "original model → id" table that the definitions
    /// importer and the level importer share. A null entry is a model our game does not import.
    /// </summary>
    public static class OriginalModels
    {
        private static readonly string[] Persons =
        {
            null, "wild", "brave", "warrior", "preacher", "spy", "firewarrior", "shaman", "angel-of-death",
        };

        private static readonly string[] Buildings =
        {
            null, "hut", "hut-2", "hut-3", "tower", "temple", "spy-training", "warrior-training", "firewarrior-training",
            "reconversion", "wall", "gate", null, "boathouse", "boathouse-2", "balloon-hut", "balloon-hut-2", "guard-post",
            "vault-of-knowledge", "prison",
        };

        private static readonly string[] Creatures =
        {
            null, "bear", "buffalo", "wolf", "eagle", "rabbit", "beaver", "fish", "fox",
        };

        private static readonly string[] Vehicles = { null, "boat", "boat-2", "balloon", "balloon-2" };

        private static readonly string[] Scenery =
        {
            null, "tree-1", "tree-2", "tree-3", "tree-4", "tree-5", "tree-6", "plant-1", "plant-2", "stone-head", "fire", "wood-pile",
            "pillar", "rock", "portal", "island", "bridge", "dormant-tree", "top-scenery", "sub-scenery",
        };

        /// <summary>
        /// The footprints of the hut look's choices (models 107, 119, 131 → shapes 39, 23, 15): id and shape. The first is the
        /// huts' own footprint.
        /// </summary>
        public static readonly (string Id, int Shape)[] HutLookFootprints = { ("hut", 39), ("hut-b", 23), ("hut-c", 15) };

        /// <summary>
        /// The attach point a building's chimney smokes from (stride 76: the hut level, hut 0, hut-2 1, hut-3 2; every other
        /// type 0).
        /// </summary>
        public static int SmokePoint(int model) => model >= 1 && model <= 3 ? model - 1 : 0;

        /// <summary>
        /// Ground shadow of a building (stride 76: 6 for models 1–16, 18, 19; 0 only for the guard post, which is no building
        /// here).
        /// </summary>
        public const int BuildingMapShadow = 6;

        private static readonly int[] SceneryShadows = { 0, 6, 6, 6, 6, 6, 6, 4, 4, 6, 4, 2, 4, 4, 6, 6, 6, 6, 6, 6 };

        /// <summary>The ground shadow of scenery model <paramref name="model"/> (0 when unknown).</summary>
        public static int SceneryMapShadow(int model) => model > 0 && model < SceneryShadows.Length ? SceneryShadows[model] : 0;

        // Effect ids are the Script4 names in lower case (M_EFFECT_REVEAL_FOG_AREA = 81 → "reveal-fog-area").
        private static readonly string[] Effects =
        {
            null, "simple-blast", "sprite-circles", "smoke", "lightning-elem", "burn-cell-obstacles", "flatten-land",
            "move-rs-pillar", "prepare-rs-land", "sphere-explode-1", "fireball", "firecloud", "ghost-army", "invisibility",
            "explode-bldg-partial", "volcano", "hypnotism", "lightning-bolt", "swamp", "angel-of-death", "whirlwind",
            "insect-plague", "firestorm", "erosion", "land-bridge", "wrath-of-god", "earthquake", "fly-thingummy",
            "sphere-explode-and-fire", "big-fire", "lightning", "flatten", "general", "shape-sparkle", "lava-flow",
            "volcano-explosions", "purify-land", "unpurify-land", "explosion-1", "explosion-2", "lava-square", "ww-element",
            "lightning-strand", "ww-dust", "raise-land", "lower-land", "hill", "valley", "place-tree", "rise", "dip",
            "rein-rock-debris", "clear-cell-things", "place-shaman", "place-wild", "bldg-smoke", "much-simpler-blast",
            "tumbling-branch", "conversion-flash", "hypnosis-flash", "sparkle", "small-sparkle", "explosion-3",
            "rock-explosion", "lava-gloop", "splash", "smoke-cloud", "smoke-cloud-constant", "fireball-2",
            "ground-shockwave", "orbiter", "big-sparkle", "meteor", "convert-wild", "bldg-smoke-2-full",
            "bldg-smoke-2-partial", "bldg-damaged-smoke", "delete-rs-pillars", "spell-blast", "firestorm-smoke",
            "player-dead", "reveal-fog-area", "shield", "boat-hut-repair", "reedy-grass", "swamp-mist", "armageddon",
            "bloodlust", "teleport", "atlantis-set", "atlantis-invoke", "statue-to-aod", "fill-one-shots", "fire-roll-elem",
            "arma-arena",
        };

        // Model 0 is "none" and model 1 (Burn) never appears in the game; 22 and above are the landscape tools of the editor
        // (hill, rise…), not spells a tribe can have.
        private static readonly string[] Spells =
        {
            null, null, "blast", "lightning", "whirlwind", "insect-plague", "invisibility", "hypnotism", "firestorm", "ghost-army",
            "erosion", "swamp", "land-bridge", "angel-of-death", "earthquake", "flatten", "volcano", "convert", "armageddon",
            "shield", "bloodlust", "teleport",
        };

        /// <summary>Unit id of a person model, or null.</summary>
        public static string PersonId(int model) => At(Persons, model);

        /// <summary>Building id of a building model, or null.</summary>
        public static string BuildingId(int model) => At(Buildings, model);

        /// <summary>Unit id of a creature model, or null.</summary>
        public static string CreatureId(int model) => At(Creatures, model);

        /// <summary>Vehicle id of a vehicle model, or null.</summary>
        public static string VehicleId(int model) => At(Vehicles, model);

        /// <summary>Scenery id of a scenery model, or null.</summary>
        public static string SceneryId(int model) => At(Scenery, model);

        /// <summary>Effect id of an effect model, or null.</summary>
        public static string EffectId(int model) => At(Effects, model);

        /// <summary>Spell id of a spell model, or null (none, Burn, and the landscape tools from 22 on).</summary>
        public static string SpellId(int model) => At(Spells, model);

        /// <summary>Highest spell model that maps to a spell.</summary>
        public static int LastSpellModel => Spells.Length - 1;

        /// <summary>Highest building model that maps to a building.</summary>
        public static int LastBuildingModel => Buildings.Length - 1;

        /// <summary>
        /// True for the building models a player can place from the build panel. The original has eight buildable kinds: the
        /// hut (always placed as the first stage, it grows into the second and third), the drum tower, the temple, spy, warrior
        /// and firewarrior training, the boathouse and the balloon hut. The headers also set the bits of the hut stages, the
        /// wall, the gate, the guard post, the vault of knowledge and the prison, which are not built from the panel, so a
        /// level's buildable list ignores them.
        /// </summary>
        public static bool IsBuildable(int model) =>
            model == 1 || model == 4 || model == 5 || model == 6 || model == 7 || model == 8 || model == 13 || model == 15;

        /// <summary>
        /// True for the spell models a level can grant for good. Armageddon (18), Bloodlust (20) and Teleport (21) are special:
        /// the original only grants them for a while, by discovery (levels 16 to 19), and they share one slot of the spell
        /// panel. Their bits in a header's permanent mask are editor leftovers.
        /// </summary>
        public static bool IsPermanentSpell(int model) => SpellId(model) != null && model != 18 && model != 20 && model != 21;

        /// <summary>The highest scenery model the table names.</summary>
        public static int LastSceneryModel => Scenery.Length - 1;

        private static string At(string[] table, int model) => (uint)model < (uint)table.Length ? table[model] : null;
    }
}
