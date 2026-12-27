namespace Populous.Data.Definitions
{
    /// <summary>
    /// The fields of a <see cref="BuildingDefinition"/> but its id (plan F9, D2), filled with an object initializer and
    /// passed by <c>in</c>. Wood in units (1 = one original load of 100), times in the building's turns, heights in
    /// height units, distances in world units.
    /// </summary>
    public struct BuildingDefinitionValues
    {
        /// <summary>Wood units to build it (D3).</summary>
        public int WoodCost;

        /// <summary>Builders it takes at most (the original's <c>BLDG_MAX_BUILD_*</c>).</summary>
        public int MaxBuilders;

        /// <summary>Builders sent to flatten its ground.</summary>
        public int FlattenBuilders;

        /// <summary>Height units a builder moves a point per hit.</summary>
        public int FlattenStep;

        /// <summary>Builders work within this distance of the plan (world units).</summary>
        public int WorkRadius;

        /// <summary>Wood units a plan needs before the building appears.</summary>
        public int StartWoodUnits;

        /// <summary>Occupants it takes.</summary>
        public int Room;

        /// <summary>People it adds to its tribe's population cap (role housing).</summary>
        public int Housing;

        /// <summary>Base growth time of a new brave (the original's <c>HUT*_SPROG_TIME</c>); 0 when it grows none.</summary>
        public int SprogTurns;

        /// <summary>How far short of a new brave the growth counter starts when it is finished (0 = empty).</summary>
        public int SprogStartShort;

        /// <summary>The building it upgrades into, or null.</summary>
        public string UpgradeTo;

        /// <summary>Upgrade progress needed (0 = no upgrade).</summary>
        public int UpgradeTurns;

        /// <summary>Damage that costs one wood unit.</summary>
        public int DamageLimit;

        /// <summary>Ground shadow strength on each body cell (see BuildingDefinition.MapShadow).</summary>
        public int MapShadow;

        /// <summary>Top of its model above its base, in height units (see BuildingDefinition.Height); 0: unknown.</summary>
        public int Height;

        /// <summary>Footprint shape of each choice of the building's look (see BuildingDefinition.LookFootprints); null: none.</summary>
        public string[] LookFootprints;

        /// <summary>The model faces per look choice and owner layer (see BuildingDefinition.Faces); null: none.</summary>
        public BuildingFaceSet[] Faces;

        /// <summary>Attach point the chimney smokes from (see BuildingDefinition.SmokePoint).</summary>
        public int SmokePoint;

        /// <summary>Per-model attach point offsets (see BuildingDefinition.AttachOffsets); null: none.</summary>
        public int[][] AttachOffsets;

        /// <summary>Height units a level point moves per turn while the ground settles.</summary>
        public int SettleStep;

        /// <summary>A level point off by more than this explodes the building.</summary>
        public int ExplodeLimit;

        /// <summary>False when flooding never sinks it (vault, prison).</summary>
        public bool CanSink;

        /// <summary>Unit its growth makes; null = <see cref="BuildingDefinition.DefaultSprogUnit"/>.</summary>
        public string SprogUnit;

        /// <summary>Effect at its explosion; null = <see cref="BuildingDefinition.DefaultExplodeEffect"/>.</summary>
        public string ExplodeEffect;

        /// <summary>Attach point its guard stands on; null = <see cref="BuildingDefinition.DefaultGuardPoint"/>.</summary>
        public int? GuardPoint;

        /// <summary>Unit type its training makes (the <c>training</c> role); null = none.</summary>
        public string Trains;

        /// <summary>Vehicle its workers make (the <c>vehicles</c> role); null = none.</summary>
        public string Makes;

        /// <summary>Distance of the vehicle's work and exit point ahead of the anchor (in the original: boathouse 512, balloon
        /// hut 1,280).</summary>
        public int ExitAhead;

        /// <summary>Turn of that point from its heading (balloon hut −512).</summary>
        public int ExitTurn;

        /// <summary>Height a new vehicle is lifted above the ground at the exit (a coastal hut's boat 0).</summary>
        public int ExitLift;

        /// <summary>
        /// Effect it spawns on its cell while its water channel has no access to the sea (the <c>coastal</c> role; in the
        /// original: effect 83, boat-hut-repair); null = none.
        /// </summary>
        public string ChannelEffect;

        /// <summary>Height its workers stand above the ground (in the original: boathouse 70, balloon hut 116).</summary>
        public int WorkerLift;

        /// <summary>Its footprint's id.</summary>
        public string Footprint;

        /// <summary>What it does.</summary>
        public BuildingRoles Roles;

        /// <summary>The parts of its info popup.</summary>
        public InfoModules Info;
    }
}
