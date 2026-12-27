using System;
using System.Collections.Generic;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// A kind of building (plan F9, D2): every per-type number of the original as data, its footprint by id and its roles.
    /// Wood in units (1 = one original load of 100).
    /// </summary>
    public sealed class BuildingDefinition : IEquatable<BuildingDefinition>
    {
        private static readonly string[] RoleNames =
        {
            "housing", "sprog", "auto-occupy", "garrison", "training", "vehicles", "near-exempt", "coastal", "level-only", "fireproof",
            "level-ground", "prison", "door-queue", "worship-site",
        };

        private static readonly string[] InfoNames =
        {
            "occupants", "builders", "wood", "growth-bar", "upgrade-bar", "training-bar", "vehicle-wood", "worship", "prisoners",
            "owner-icon",
        };

        /// <summary>A building definition.</summary>
        /// <exception cref="ArgumentException">Invalid id, footprint or upgrade id, or a negative value.</exception>
        public BuildingDefinition(string id, in BuildingDefinitionValues values)
        {
            Id = DefinitionId.Require(id, "building");
            WoodCost = DefinitionId.NotNegative(values.WoodCost, id, "woodCost");
            MaxBuilders = DefinitionId.NotNegative(values.MaxBuilders, id, "maxBuilders");
            FlattenBuilders = DefinitionId.NotNegative(values.FlattenBuilders, id, "flattenBuilders");
            FlattenStep = DefinitionId.NotNegative(values.FlattenStep, id, "flattenStep");
            WorkRadius = DefinitionId.NotNegative(values.WorkRadius, id, "workRadius");
            StartWoodUnits = DefinitionId.NotNegative(values.StartWoodUnits, id, "startWoodUnits");
            Room = DefinitionId.NotNegative(values.Room, id, "room");
            Housing = DefinitionId.NotNegative(values.Housing, id, "housing");
            SprogTurns = DefinitionId.NotNegative(values.SprogTurns, id, "sprogTurns");
            SprogStartShort = DefinitionId.NotNegative(values.SprogStartShort, id, "sprogStartShort");
            UpgradeTo = values.UpgradeTo == null ? null : DefinitionId.Require(values.UpgradeTo, "upgrade");
            UpgradeTurns = DefinitionId.NotNegative(values.UpgradeTurns, id, "upgradeTurns");
            DamageLimit = DefinitionId.NotNegative(values.DamageLimit, id, "damageLimit");
            MapShadow = Math.Min(MaxMapShadow, DefinitionId.NotNegative(values.MapShadow, id, "mapShadow"));
            Height = DefinitionId.NotNegative(values.Height, id, "height");
            LookFootprints = values.LookFootprints != null ? (string[])values.LookFootprints.Clone() : Array.Empty<string>();
            Faces = values.Faces != null ? (BuildingFaceSet[])values.Faces.Clone() : Array.Empty<BuildingFaceSet>();
            SmokePoint = DefinitionId.NotNegative(values.SmokePoint, id, "smokePoint");
            AttachOffsets = CheckAttachOffsets(values.AttachOffsets, id);
            SettleStep = DefinitionId.NotNegative(values.SettleStep, id, "settleStep");
            ExplodeLimit = DefinitionId.NotNegative(values.ExplodeLimit, id, "explodeLimit");
            CanSink = values.CanSink;
            SprogUnit = values.SprogUnit == null ? DefaultSprogUnit : DefinitionId.Require(values.SprogUnit, "sprog unit");
            ExplodeEffect = values.ExplodeEffect == null ? DefaultExplodeEffect : DefinitionId.Require(values.ExplodeEffect, "explode effect");
            GuardPoint = DefinitionId.NotNegative(values.GuardPoint ?? DefaultGuardPoint, id, "guardPoint");
            Trains = values.Trains == null ? null : DefinitionId.Require(values.Trains, "trains");
            Makes = values.Makes == null ? null : DefinitionId.Require(values.Makes, "makes");
            ExitAhead = DefinitionId.NotNegative(values.ExitAhead, id, "exitAhead");
            ExitTurn = values.ExitTurn;
            ExitLift = DefinitionId.NotNegative(values.ExitLift, id, "exitLift");
            WorkerLift = DefinitionId.NotNegative(values.WorkerLift, id, "workerLift");
            ChannelEffect = values.ChannelEffect == null ? null : DefinitionId.Require(values.ChannelEffect, "channel effect");
            Footprint = DefinitionId.Require(values.Footprint, "footprint");
            Roles = values.Roles;
            Info = values.Info;
        }

        /// <summary>This building with the model faces and attach points of <paramref name="geometry"/> (plan F18.5.3: they come from the player's copy, the numbers from us).</summary>
        public BuildingDefinition WithGeometryOf(BuildingDefinition geometry) => new BuildingDefinition(Id, new BuildingDefinitionValues
        {
            WoodCost = WoodCost,
            MaxBuilders = MaxBuilders,
            FlattenBuilders = FlattenBuilders,
            FlattenStep = FlattenStep,
            WorkRadius = WorkRadius,
            StartWoodUnits = StartWoodUnits,
            Room = Room,
            Housing = Housing,
            SprogTurns = SprogTurns,
            SprogStartShort = SprogStartShort,
            UpgradeTo = UpgradeTo,
            UpgradeTurns = UpgradeTurns,
            DamageLimit = DamageLimit,
            MapShadow = MapShadow,
            Height = Height,
            LookFootprints = (string[])LookFootprints,
            Faces = (BuildingFaceSet[])geometry.Faces,
            SmokePoint = SmokePoint,
            AttachOffsets = (int[][])geometry.AttachOffsets,
            SettleStep = SettleStep,
            ExplodeLimit = ExplodeLimit,
            CanSink = CanSink,
            SprogUnit = SprogUnit,
            ExplodeEffect = ExplodeEffect,
            GuardPoint = GuardPoint,
            Trains = Trains,
            Makes = Makes,
            ExitAhead = ExitAhead,
            ExitTurn = ExitTurn,
            ExitLift = ExitLift,
            ChannelEffect = ChannelEffect,
            WorkerLift = WorkerLift,
            Footprint = Footprint,
            Roles = Roles,
            Info = Info,
        });

        /// <summary>Stable id ("hut", "temple"…).</summary>
        public string Id { get; }

        /// <summary>Wood units to build it.</summary>
        public int WoodCost { get; }

        /// <summary>Builders it takes at most.</summary>
        public int MaxBuilders { get; }

        /// <summary>Builders sent to flatten its ground.</summary>
        public int FlattenBuilders { get; }

        /// <summary>Height units a builder moves a point per hit.</summary>
        public int FlattenStep { get; }

        /// <summary>Builders work within this distance of the plan (world units).</summary>
        public int WorkRadius { get; }

        /// <summary>Wood units a plan needs before the building appears.</summary>
        public int StartWoodUnits { get; }

        /// <summary>Occupants it takes.</summary>
        public int Room { get; }

        /// <summary>People it adds to its tribe's population cap (role <see cref="BuildingRoles.Housing"/>).</summary>
        public int Housing { get; }

        /// <summary>Base growth time of a new brave; 0 when it grows none.</summary>
        public int SprogTurns { get; }

        /// <summary>
        /// How far short of a new brave its growth counter starts each time it is finished, 0 = empty (the huts).
        /// </summary>
        public int SprogStartShort { get; }

        /// <summary>The building it upgrades into, or null.</summary>
        public string UpgradeTo { get; }

        /// <summary>Upgrade progress needed (0 = none).</summary>
        public int UpgradeTurns { get; }

        /// <summary>Damage that costs one wood unit.</summary>
        public int DamageLimit { get; }

        /// <summary>The most ground shadow a cell holds (a 4-bit value in the original).</summary>
        public const int MaxMapShadow = 15;

        /// <summary>
        /// Ground shadow added to each of its body cells (6 for buildings): the cell's terrain point is darkened by it. While
        /// built, scaled by the stage (stage / 3) unless the definition is an upgrade stage.
        /// </summary>
        public int MapShadow { get; }

        /// <summary>
        /// Top of its model above its base (height units; the highest model point of any of its looks, point · scale >> 8):
        /// flyers keep clear of it (ours: balloons went through towers). 0 = unknown.
        /// </summary>
        public int Height { get; }

        /// <summary>
        /// The footprint shape of each choice of the building's look, for that choice's own points (the original's hut models
        /// 107, 119, 131 have shapes 39, 23, 15 with their own chimneys); empty: the footprint serves every choice. The
        /// simulation keeps <see cref="Footprint"/> for cells, door and spawn.
        /// </summary>
        public IReadOnlyList<string> LookFootprints { get; }

        /// <summary>
        /// The faces of its models for the flying debris: one set for every owner, one per owner layer (4), or one per look
        /// choice and owner layer (choice · 4 + layer); empty: no debris flies.
        /// </summary>
        public IReadOnlyList<BuildingFaceSet> Faces { get; }

        /// <summary>The face set of look choice <paramref name="look"/> and owner layer <paramref name="layer"/> (0 … 7), or null.</summary>
        public BuildingFaceSet FacesOf(int look, int layer)
        {
            int count = Faces.Count;
            if (count == 0)
            {
                return null;
            }

            int index = SetIndex(count, look, layer);
            return Faces[index];
        }

        /// <summary>
        /// Attach point the chimney smokes from (the hut level: hut 0, hut-2 1, hut-3 2).
        /// </summary>
        public int SmokePoint { get; }

        /// <summary>
        /// Values of one attach offset set: (x, height, z) for each heading quarter, the same for every point. A set may give
        /// each of its <see cref="MovedAttachPoints"/> points its own instead, one after the other (three times as many values):
        /// the styles 5-8, whose chimney and seat move apart.
        /// </summary>
        public const int AttachOffsetValues = 12;

        /// <summary>
        /// The original's <c>data/smoke.txt</c> offsets of its models (whose models put the chimney and the seat elsewhere than
        /// the blue model's shape says): one set for every owner, one per owner layer (4 or 8), or one per look choice and
        /// owner layer (<see cref="SetIndex"/>); each set (x, height, z) for heading quarters 0 … 3, for all its points or
        /// point by point (<see cref="AttachOffsetValues"/>), world units. Empty: none.
        /// </summary>
        public IReadOnlyList<int[]> AttachOffsets { get; }

        /// <summary>
        /// The offset look choice <paramref name="look"/> and owner layer <paramref name="layer"/> add to attach point
        /// <paramref name="point"/> at heading quarter <paramref name="quarter"/>; false (all zero) when none (points 3 and up
        /// never move).
        /// </summary>
        public bool TryAttachOffset(int look, int layer, int quarter, int point, out int x, out int height, out int z)
        {
            x = height = z = 0;
            int count = AttachOffsets.Count;
            if (count == 0 || point < 0 || point >= MovedAttachPoints)
            {
                return false;
            }

            int index = SetIndex(count, look, layer);
            int[] set = AttachOffsets[index];
            int own = set.Length > AttachOffsetValues ? point * AttachOffsetValues : 0;
            int at = own + ((quarter & 3) * 3);
            x = set[at];
            height = set[at + 1];
            z = set[at + 2];
            return x != 0 || height != 0 || z != 0;
        }

        /// <summary>
        /// The set of look choice <paramref name="look"/> and owner layer <paramref name="layer"/> among <paramref name="count"/>
        /// sets: one for every owner; else sets per look of the original's 4 owner layers or of all 8 (a count that is a multiple
        /// of 8), choice · layers + layer. A layer past the sets' (styles 5-8 on 4-layer data) wraps onto layers 0-3.
        /// </summary>
        public static int SetIndex(int count, int look, int layer)
        {
            if (count <= 1)
            {
                return 0;
            }

            int layers = count % 8 == 0 ? 8 : 4;
            int looks = Math.Max(1, count / layers);
            return ((((look < 0 ? 0 : look) % looks) * layers) + (layer & (layers - 1))) % count;
        }

        /// <summary>Attach points the model offsets move (in the original: n &lt; 3).</summary>
        public const int MovedAttachPoints = 3;

        private static int[][] CheckAttachOffsets(int[][] sets, string id)
        {
            if (sets == null || sets.Length == 0)
            {
                return Array.Empty<int[]>();
            }

            if (sets.Length != 1 && sets.Length % 4 != 0)
            {
                throw new ArgumentException("building " + id + ": attachOffsets needs 1 set or 4 or 8 per look (one per owner layer)");
            }

            var copy = new int[sets.Length][];
            for (int i = 0; i < sets.Length; i++)
            {
                if (sets[i] == null || (sets[i].Length != AttachOffsetValues && sets[i].Length != AttachOffsetValues * MovedAttachPoints))
                {
                    throw new ArgumentException("building " + id + ": attach offset set " + i + " needs " + AttachOffsetValues + " values, or as many for each of its "
                        + MovedAttachPoints + " points");
                }

                copy[i] = (int[])sets[i].Clone();
            }

            return copy;
        }

        /// <summary>Height units a level point moves per turn while the ground settles.</summary>
        public int SettleStep { get; }

        /// <summary>A level point off by more than this explodes the building.</summary>
        public int ExplodeLimit { get; }

        /// <summary>False when flooding never sinks it.</summary>
        public bool CanSink { get; }

        /// <summary>The unit a hut's growth makes when the file names none (in the original: a brave).</summary>
        public const string DefaultSprogUnit = "brave";

        /// <summary>The effect at an explosion when the file names none (in the original: effect 1, simple blast).</summary>
        public const string DefaultExplodeEffect = "simple-blast";

        /// <summary>The guard's attach point when the file names none (the drum tower's point 1).</summary>
        public const int DefaultGuardPoint = 1;

        /// <summary>Unit id its growth (<c>sprog</c> role) makes.</summary>
        public string SprogUnit { get; }

        /// <summary>Effect id spawned when it explodes.</summary>
        public string ExplodeEffect { get; }

        /// <summary>Attach point a garrison's occupant stands on.</summary>
        public int GuardPoint { get; }

        /// <summary>Unit type its training makes (plan F11.6; the <c>training</c> role), or null.</summary>
        public string Trains { get; }

        /// <summary>Vehicle its workers make (plan F12.1.5; the <c>vehicles</c> role), or null.</summary>
        public string Makes { get; }

        /// <summary>Distance of the vehicle work and exit point ahead of the anchor.</summary>
        public int ExitAhead { get; }

        /// <summary>Turn of the work and exit point from the building's heading.</summary>
        public int ExitTurn { get; }

        /// <summary>Height a new vehicle is lifted above the ground at the exit.</summary>
        public int ExitLift { get; }

        /// <summary>Height its vehicle workers stand above the ground.</summary>
        public int WorkerLift { get; }

        /// <summary>Effect it spawns while its water channel has no access to the sea (coastal buildings), or null.</summary>
        public string ChannelEffect { get; }

        /// <summary>Its footprint's id.</summary>
        public string Footprint { get; }

        /// <summary>What it does.</summary>
        public BuildingRoles Roles { get; }

        /// <summary>The parts of its info popup.</summary>
        public InfoModules Info { get; }

        /// <summary>True when it has every role of <paramref name="roles"/>.</summary>
        public bool Has(BuildingRoles roles) => (Roles & roles) == roles;

        /// <summary>The file names of <paramref name="roles"/>, in flag order.</summary>
        public static string[] RoleNamesOf(BuildingRoles roles) => NamesOf(RoleNames, (int)roles);

        /// <summary>The role of a file name.</summary>
        /// <exception cref="ArgumentException">An unknown name.</exception>
        public static BuildingRoles ParseRole(string name) => (BuildingRoles)Parse(RoleNames, name, "building role");

        /// <summary>The file names of <paramref name="modules"/>, in flag order.</summary>
        public static string[] InfoNamesOf(InfoModules modules) => NamesOf(InfoNames, (int)modules);

        /// <summary>The info module of a file name.</summary>
        /// <exception cref="ArgumentException">An unknown name.</exception>
        public static InfoModules ParseInfo(string name) => (InfoModules)Parse(InfoNames, name, "info module");

        /// <inheritdoc />
        public bool Equals(BuildingDefinition other) =>
            other != null && Id == other.Id && WoodCost == other.WoodCost && MaxBuilders == other.MaxBuilders
            && FlattenBuilders == other.FlattenBuilders && FlattenStep == other.FlattenStep && WorkRadius == other.WorkRadius
            && StartWoodUnits == other.StartWoodUnits && Room == other.Room && Housing == other.Housing && SprogTurns == other.SprogTurns
            && SprogStartShort == other.SprogStartShort
            && UpgradeTo == other.UpgradeTo && UpgradeTurns == other.UpgradeTurns && DamageLimit == other.DamageLimit && MapShadow == other.MapShadow && Height == other.Height && SmokePoint == other.SmokePoint
            && System.Linq.Enumerable.SequenceEqual(LookFootprints, other.LookFootprints)
            && System.Linq.Enumerable.SequenceEqual(Faces, other.Faces)
            && SameOffsets(AttachOffsets, other.AttachOffsets)
            && SettleStep == other.SettleStep && ExplodeLimit == other.ExplodeLimit && CanSink == other.CanSink
            && SprogUnit == other.SprogUnit && ExplodeEffect == other.ExplodeEffect && GuardPoint == other.GuardPoint && Trains == other.Trains
                && Makes == other.Makes && ExitAhead == other.ExitAhead && ExitTurn == other.ExitTurn && ExitLift == other.ExitLift
                && WorkerLift == other.WorkerLift && ChannelEffect == other.ChannelEffect
            && Footprint == other.Footprint && Roles == other.Roles && Info == other.Info;

        private static bool SameOffsets(IReadOnlyList<int[]> a, IReadOnlyList<int[]> b)
        {
            if (a.Count != b.Count)
            {
                return false;
            }

            for (int i = 0; i < a.Count; i++)
            {
                if (!System.Linq.Enumerable.SequenceEqual(a[i], b[i]))
                {
                    return false;
                }
            }

            return true;
        }

        /// <inheritdoc />
        public override bool Equals(object obj) => Equals(obj as BuildingDefinition);

        /// <inheritdoc />
        public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Id);

        /// <inheritdoc />
        public override string ToString() => "building " + Id;

        private static string[] NamesOf(string[] names, int bits)
        {
            int count = 0;
            for (int i = 0; i < names.Length; i++)
            {
                count += (bits & (1 << i)) != 0 ? 1 : 0;
            }

            var result = new string[count];
            int n = 0;
            for (int i = 0; i < names.Length; i++)
            {
                if ((bits & (1 << i)) != 0)
                {
                    result[n++] = names[i];
                }
            }

            return result;
        }

        private static int Parse(string[] names, string name, string what)
        {
            int index = Array.IndexOf(names, name);
            if (index < 0)
            {
                throw new ArgumentException("unknown " + what + " \"" + name + "\"");
            }

            return 1 << index;
        }
    }
}
