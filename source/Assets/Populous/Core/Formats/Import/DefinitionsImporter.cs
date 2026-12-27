using System;
using System.Collections.Generic;
using Populous.Data.Definitions;
using Populous.Formats.Constants;
using Populous.Formats.Models;

namespace Populous.Formats.Import
{
    /// <summary>
    /// Builds <see cref="GameDefinitions"/> from <c>constant.dat</c>. The "constant → field" table below is the only place that
    /// knows the original names. Each value is read the way the original reads it
    /// <list type="bullet">
    /// <item>a name the file sets takes the file's (first) value;</item>
    /// <item>a name the file does not set keeps the original's compiled default (reported);</item>
    /// <item>a name the file sets but the original does not know is ignored by the game, so it is reported and unused.</item>
    /// </list>
    /// Every row declares the unit its field expects, and the import stops if the catalogue gives the constant another unit, so
    /// a time can never land in a speed. Constants no field reads are listed in the report for later phases. Buildings (plan
    /// F9.2) take the original's type table (<see cref="OriginalBuildingTypes"/>) with the constants on top, wood in units (÷
    /// 100, rounded up, at least 1), and their footprints from <c>shapes.dat</c>.
    /// </summary>
    public static class DefinitionsImporter
    {
        private static readonly ConstantField None = default;

        /// <summary>Names of the shipped file that are not in the original's table, so the game never reads them.</summary>
        private static readonly string[] IgnoredByExe =
        {
            "CONV_SUPER", "CONV_TEMPLE", "CONV_WARRIOR", "CONV_RECONV", "WOOD_SHAMAN", "WOOD_SPY", "FIGHT_DAMAGE_SHAMAN",
            "SW_BLAST_RATE_TOWER", "MANA_UPDATE_FREQ", "TRIGGER_REACTIVATE_TIME", "SP_1_OFF_MAX_ARMAGEDDON", "BLAST_DAMAGE_AOD",
        };

        /// <summary>
        /// Imports the definitions; footprints from <paramref name="shapes"/> (<c>shapes.dat</c>), or one cell each when null
        /// (reported); the buildings' debris faces from <paramref name="buildingBank"/> (the campaign's object bank), none when null;
        /// the non-blue models' attach point offsets from <paramref name="smokeOffsets"/> (<c>data/smoke.txt</c> by object record,
        /// <see cref="SmokeOffsetsReader"/>), none when null.
        /// </summary>
        /// <exception cref="ArgumentNullException">No constants or no report.</exception>
        /// <exception cref="InvalidOperationException">A table row expects another unit than the catalogue's.</exception>
        public static GameDefinitions Import(OriginalConstantSet constants, ImportReport report, OriginalShape[] shapes = null,
            OriginalModelBank buildingBank = null, IReadOnlyDictionary<int, int[]> smokeOffsets = null)
        {
            if (constants == null)
            {
                throw new ArgumentNullException(nameof(constants));
            }

            if (report == null)
            {
                throw new ArgumentNullException(nameof(report));
            }

            var used = new HashSet<string>(StringComparer.Ordinal);
            int Read(ConstantField field) => ReadField(constants, field, report, used);

            var bonus = new int[8];
            for (int band = 0; band < bonus.Length; band++)
            {
                bonus[band] = Read(Field("ALT_BAND_" + band + "_SPELL_INCR", ConstantUnit.Percent, 100));
            }

            var rules = new GameRules(
                Read(Field("START_MANA", ConstantUnit.Mana, 42000)),
                Read(Field("MAX_MANA", ConstantUnit.Mana, 1000000)),
                // Every tribe gets the human player's mana rate; COMPUTER_MANA_ADJUST is not imported (one set of rules for
                // every tribe, human or computer).
                Read(Field("HUMAN_MANA_ADJUST", ConstantUnit.Percent, 200)),
                Read(Field("WALK_ALT_DIFF2", ConstantUnit.Height, 384)),
                Read(Field("BUILD_ALT_DIFF2", ConstantUnit.Height, 160)),
                bonus,
                // Not in constant.dat: the original's fixed limits per tribe, kept as game rules (plan F5, D3).
                peoplePerTribeCap: GameRules.DefaultPeoplePerTribeCap,
                buildingsPerTribeCap: GameRules.DefaultBuildingsPerTribeCap,
                // Not in the original: our selection rules (plan F6, D4): ten groups, the original's 20-cell box.
                commandGroups: GameRules.DefaultCommandGroups,
                selectionBoxMaxSideUnits: GameRules.DefaultSelectionBoxMaxSideUnits);

            var units = new List<UnitDefinition>
            {
                Unit("brave", UnitRole.Brave, "BRAVE", 1400, "BRAVE_SPEED", 64, "BRAVE", 15, "BRAVE", 60, Read, "BRAVE", 4, "BRAVE", 1),
                Unit("warrior", UnitRole.Warrior, "WARR", 1800, "WARRIOR_SPEED", 48, "WARR", 4, "WARR", 180, Read, "WARRIOR", 7, "WARR", 3),
                Unit("preacher", UnitRole.Preacher, "PREACH", 1400, "RELIGIOUS_SPEED", 48, "PREACH", 4, "PREACH", 60, Read, "RELIGIOUS", 5, "PREACH", 3),
                Unit("spy", UnitRole.Spy, "SPY", 1400, "SPY_SPEED", 64, "SPY", 4, "SPY", 60, Read, "SPY", 5, "SPY", 3),
                Unit("firewarrior", UnitRole.Firewarrior, "SWARR", 1200, "SUPER_WARRIOR_SPEED", 32, "SWARR", 4, "SWARR", 180, Read, "SUPER_WARRIOR", 8, "SWARR", 6),
                Unit("shaman", UnitRole.Shaman, "SHAMEN", 900, "MEDICINE_MAN_SPEED", 56, "SHAMEN", 32, "SHAMEN", 60, Read, "MEDICINE_MAN", 3, null, 0),
                new UnitDefinition("angel-of-death", UnitRole.AngelOfDeath, Read(Field("LIFE_AOD", ConstantUnit.Health, 10000)),
                    Read(None), Read(None), Read(None), selectable: false, // no player commands it (plan F6, D4)
                    body: UnitBodyImporter.Angel(buildingBank, shapes)), // drawn as its 3D body
                // Not in constant.dat: the original keeps the wild person's life and speed in its person-type table (life 32,
                // move record 0 with base speed 40). Wild people gain no mana and do not fight (plan F5, F5.0).
                new UnitDefinition("wild", UnitRole.Wild, WildLife, WildSpeed, 0, 0),
            };

            var buildings = new List<BuildingDefinition>();
            var footprints = new List<FootprintDefinition>();
            var footprintIds = new HashSet<string>(StringComparer.Ordinal);
            if (shapes == null)
            {
                report.Warn("shapes.dat was not given; every building gets a one-cell footprint");
            }

            foreach (OriginalBuildingTypes.Row row in OriginalBuildingTypes.Rows)
            {
                buildings.Add(Building(row, Read, buildingBank, shapes, smokeOffsets, report));
                if (footprintIds.Add(row.Footprint))
                {
                    footprints.Add(shapes == null ? OneCell(row.Footprint) : FootprintImporter.Import(row.Footprint, shapes, row.Shape, report));
                }
            }

            // The other hut models' shapes, for their own points (the look's choices).
            foreach ((string id, int shape) in OriginalModels.HutLookFootprints)
            {
                if (footprintIds.Add(id))
                {
                    footprints.Add(shapes == null ? OneCell(id) : FootprintImporter.Import(id, shapes, shape, report));
                }
            }

            var placement = new PlacementLimits(new[]
            {
                // Plans and buildings under construction < 80; the ring at NEAR_BLDG_CELLS + 1, + 3 for the boathouse; coast
                // within 2 cells, unexplored cells refused.
                80,
                Read(Field("NEAR_BLDG_CELLS", ConstantUnit.Cells, 1)) + 1,
                Read(Field("NEAR_BLDG_CELLS", ConstantUnit.Cells, 1)) + 3,
                Read(Field("BUILD_ALT_DIFF2", ConstantUnit.Height, 160)),
                Read(Field("BOAT_HUT_ALT_DIFF2", ConstantUnit.Height, 160)),
                2,
                1,
            });
            string[] bandNames =
            {
                "00_04", "05_09", "10_14", "15_19", "20_24", "25_29", "30_34", "35_39", "40_44", "45_49",
                "50_54", "55_59", "60_64", "65_69", "70_74", "75_79", "80_84", "85_89", "90_94", "95_99",
            };
            var bands = new int[bandNames.Length];
            for (int i = 0; i < bands.Length; i++)
            {
                bands[i] = Read(Field("SPROG%_POP_BAND_" + bandNames[i] + "%", ConstantUnit.Percent, GrowthBands.Original.Percents[i]));
            }

            var economy = new EconomyRules(placement, HutRules.Original, ReincarnationRules.Original, null, new GrowthBands(bands), damage: DamageRules.Game);

            var effects = new List<EffectDefinition>(SpellImport.Effects());
            effects.AddRange(SpellEffectsImport.Effects(Read));
            effects.AddRange(ShotImport.Effects());
            effects.AddRange(PreachImport.Effects());
            effects.AddRange(SpyImport.Effects());
            effects.AddRange(SpellEffectsImport.ArmageddonEffects());
            var effectIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (EffectDefinition effect in effects)
            {
                effectIds.Add(effect.Id);
            }

            var spells = new List<SpellDefinition>
            {
                Spell(2, "BLAST", 18000, 2048, "BLAST", 4, 60, Read, effectIds),
                Spell(3, "BOLT", 27000, 6144, "BOLT", 4, 180, Read, effectIds),
                Spell(4, "WWIND", 41000, 4096, "WWIND", 4, 180, Read, effectIds),
                Spell(5, "PLAGUE", 61000, 6144, "PLAGUE", 4, 120, Read, effectIds),
                Spell(6, "INVIS", 67000, 4096, "INVIS", 4, 120, Read, effectIds),
                Spell(7, "HYPNO", 92000, 4096, "HYPNO", 4, 180, Read, effectIds),
                Spell(8, "FIREST", 150000, 6144, "FIREST", 4, 240, Read, effectIds),
                Spell(9, "GARMY", 205000, 4096, "GARMY", 4, 60, Read, effectIds),
                Spell(10, "EROSION", 308000, 4096, "EROSION", 4, 240, Read, effectIds),
                Spell(11, "SWAMP", 461000, 4096, "SWAMP", 4, 180, Read, effectIds),
                Spell(12, "LBRIDGE", 600000, 5120, "LBRIDGE", 4, 180, Read, effectIds),
                Spell(13, "AOD", 680000, 3072, "AOD", 4, 300, Read, effectIds),
                Spell(14, "QUAKE", 760000, 4096, "QUAKE", 4, 240, Read, effectIds),
                Spell(15, "FLATTEN", 840000, 4096, "FLATTEN", 4, 240, Read, effectIds),
                Spell(16, "VOLCANO", 920000, 3072, "VOLCANO", 4, 300, Read, effectIds),
                Spell(17, "CONVERT_WILD", 12000, 8192, "CONVERT", 1, 60, Read, effectIds),
                Spell(18, "ARMAGEDDON", 999999, 8192, "ARMA", 1, 300, Read, effectIds),
                Spell(19, "SHIELD", 18100, 2048, "SHIELD", 4, 120, Read, effectIds),
                Spell(20, "BLOODLUST", 999999, 2048, "BLOODLUST", 4, 120, Read, effectIds),
                Spell(21, "TELEPORT", 999999, 10240, "TELEPORT", 4, 120, Read, effectIds),
            };

            var scenery = new List<SceneryDefinition>();
            for (int tree = 1; tree <= 6; tree++)
            {
                // Wood in units (plan F8, D17): the original amount / 100 (one load); growth points per step as is.
                int wood = Read(Field("TREE" + tree + "_WOOD_VALUE", ConstantUnit.Wood, 200));
                scenery.Add(new SceneryDefinition(OriginalModels.SceneryId(tree), wood, null, System.Math.Max(1, wood / 100),
                    Read(Field("TREE" + tree + "_WOOD_GROW", ConstantUnit.Wood, 6)), 4000, OriginalModels.SceneryMapShadow(tree)));
            }

            // The other scenery holds no wood. It still gets a definition because levels place it.
            for (int model = 7; model <= OriginalModels.LastSceneryModel; model++)
            {
                scenery.Add(new SceneryDefinition(OriginalModels.SceneryId(model), 0, mapShadow: OriginalModels.SceneryMapShadow(model),
                    height: SiteHeight(OriginalModels.SceneryId(model), buildingBank)));
            }

            // The worship sites' other looks (plan F10.7): scenery of their own, chosen by the level importer per trigger.
            foreach (string look in TriggerImport.SiteLooks)
            {
                // The gargoyle wakes an angel (level effect 91): its breakable look is object 0x9d.
                BuildingFaceSet faces = look == TriggerImport.StatueLook && buildingBank != null && StatueBreakModel < buildingBank.Count
                    && !buildingBank[StatueBreakModel].IsEmpty ? BuildingFacesImporter.Of(buildingBank, StatueBreakModel, shapes) : null;
                scenery.Add(new SceneryDefinition(look, 0, mapShadow: OriginalModels.SceneryMapShadow(9), faces: faces,
                    height: SiteHeight(look, buildingBank)));
            }

            VehicleDefinition[] vehicles = OriginalVehicleTypes.Import(Read); // plan F12.1.1
            for (int i = 0; i < constants.All.Count; i++)
            {
                string name = constants.All[i].Name;
                if (used.Contains(name))
                {
                    continue;
                }

                if (Array.IndexOf(IgnoredByExe, name) >= 0)
                {
                    report.Warn(name + " is in constant.dat but popTB.exe never reads it; not imported");
                }

                report.AddUnusedConstant(name);
            }

            IReadOnlyList<StatusDefinition> statuses = SpellImport.Statuses(Read);
            return new GameDefinitions(TimeBase.Original, rules, units, buildings, spells, scenery, vehicles: vehicles, footprints: footprints, economy: economy,
                navigation: NavigationRules.Timed, effects: effects, statuses: statuses, projectiles: Projectiles(), deaths: SpellImport.Deaths(),
                ai: OriginalAiTraits.Create());
        }

        /// <summary>Reads one field (the unit check and the default rule of the class summary).</summary>
        /// <exception cref="InvalidOperationException">The catalogue gives the constant another unit.</exception>
        internal static int ReadField(OriginalConstantSet constants, ConstantField field, ImportReport report, ISet<string> used)
        {
            if (field.IsNone)
            {
                return 0;
            }

            if (ConstantCatalog.TryGetUnit(field.Name, out ConstantUnit unit) && unit != field.Unit)
            {
                throw new InvalidOperationException("constant " + field.Name + " is in " + unit + ", but its field expects " + field.Unit);
            }

            used.Add(field.Name);
            if (constants.TryGet(field.Name, out OriginalConstant constant))
            {
                return constant.Value;
            }

            report.Warn(field.Name + " is not in constant.dat; the executable's default " + field.ExeDefault + " is used");
            return field.ExeDefault;
        }

        /// <summary>How far short of a brave a finished hut's growth counter starts (in the original: threshold −
        /// 0x36).</summary>
        internal const int HutSprogStartShort = 0x36;

        /// <summary>Life of a wild person in the original (person-type table).</summary>
        internal const int WildLife = 32;

        /// <summary>Base speed of a wild person in the original, world units per turn (move table).</summary>
        internal const int WildSpeed = 40;

        internal static ConstantField Field(string name, ConstantUnit unit, int exeDefault) => new ConstantField(name, unit, exeDefault);

        private static UnitDefinition Unit(string id, UnitRole role, string life, int lifeDefault, string speed, int speedDefault,
            string mana, int manaDefault, string damage, int damageDefault, Func<ConstantField, int> read, string tower, int towerDefault,
            string conv, int convDefault)
        {
            int melee = read(Field("FIGHT_DAMAGE_" + damage, ConstantUnit.Damage, damageDefault));
            return new UnitDefinition(id, role,
                read(Field("LIFE_" + life, ConstantUnit.Health, lifeDefault)),
                read(Field(speed, ConstantUnit.WorldUnitsPerTurn, speedDefault)),
                read(Field("MANA_F_" + mana, ConstantUnit.Mana, manaDefault)),
                melee,
                combat: Combat(role, melee, tower, towerDefault, conv, convDefault, read));
        }

        // The spells' projectiles, then the people's shots (F11.7).
        private static IReadOnlyList<ProjectileDefinition> Projectiles()
        {
            var projectiles = new List<ProjectileDefinition>(SpellImport.Projectiles());
            projectiles.AddRange(ShotImport.Projectiles());
            return projectiles;
        }

        // A unit type's combat numbers (plan F11.2): the original's person-type table for the role (UnitCombat.ForRole) with
        // constant.dat on top: the drum-tower radius (*_DT_RADIUS), the training cost (CONV_*, the first value of the file),
        // the firewarrior's fire rate and the warrior's blast share (SW_BLAST_DAMAGE_WARR, a percent the game turns into
        // 1/256).
        private static UnitCombat Combat(UnitRole role, int melee, string tower, int towerDefault, string conv, int convDefault,
            Func<ConstantField, int> read)
        {
            UnitCombat table = UnitCombat.ForRole(role, melee);
            var values = new int[table.Values.Count];
            for (int i = 0; i < values.Length; i++)
            {
                values[i] = table.Values[i];
            }

            values[8] = read(Field(tower + "_DT_RADIUS", ConstantUnit.Cells, towerDefault));
            values[7] = conv == null ? convDefault : read(Field("CONV_" + conv, ConstantUnit.Count, convDefault)); // CONV_SHAMEN: not in the file
            if (role == UnitRole.Firewarrior)
            {
                values[16] = read(Field("SW_FIRE_RATE", ConstantUnit.Turns, 36));
                // SW_FIRE_RATE_TOWER is not in the shipped file: the table's 36 stays.
            }
            else if (role == UnitRole.Warrior)
            {
                values[19] = read(Field("SW_BLAST_DAMAGE_WARR", ConstantUnit.Percent, 100)) * 256 / 100;
            }

            return new UnitCombat(values, table.Flags, table.Shot);
        }

        // The worship sites' objects in the campaign bank (their looks in models.json): head 45, totem 149, obelisk 8,
        // gargoyle 157, permanent head 147 (146 while worshipped; not in the campaign bank, so the head's 45).
        private static readonly (string Look, int Object)[] SiteObjects =
        {
            ("stone-head", 45), ("totem-pole", 149), ("obelisk", 8), ("gargoyle", 157), ("stone-head-147", 147), ("stone-head-147", 146),
            ("stone-head-146", 146), ("stone-head-147", 45), ("stone-head-146", 45),
        };

        // The top of a worship site's model (0 for other scenery): flyers keep clear of it.
        private static int SiteHeight(string id, OriginalModelBank bank)
        {
            int top = 0;
            foreach ((string look, int number) in SiteObjects)
            {
                if (look == id)
                {
                    top = System.Math.Max(top, BuildingFacesImporter.TopOf(bank, number));
                }
            }

            return top;
        }

        /// <summary>The object the statue breaks as.</summary>
        public const int StatueBreakModel = 0x9d;

        /// <summary>
        /// The attach point offsets of building <paramref name="definition"/> from the <c>smoke.txt</c> offsets by object record:
        /// one set per record of the building (<see cref="OriginalBuildingModels"/>: per owner layer, or per hut look and owner
        /// layer), zero for a record the file leaves out (the blue models); null when no record of it has any. The new styles'
        /// layers 4-7 take the offsets of the original layer their points come from, or the mean of the four
        /// (<see cref="OriginalBuildingModels.StyleSourceLayer"/>), and with the bank that holds the styles
        /// (<paramref name="bank"/>, <paramref name="shapes"/>) each point moves with the model around it
        /// (<see cref="StyleAttachPoints"/>).
        /// </summary>
        public static int[][] AttachOffsets(string definition, IReadOnlyDictionary<int, int[]> smokeOffsets, OriginalModelBank bank = null,
            OriginalShape[] shapes = null)
        {
            if (smokeOffsets == null)
            {
                return null;
            }

            foreach ((string id, int record, OriginalBuildingModels.Rule rule) in OriginalBuildingModels.Rows)
            {
                if (id != definition)
                {
                    continue;
                }

                int looks = rule == OriginalBuildingModels.Rule.Hut ? OriginalBuildingModels.HutBases.Length : 1;
                int layers = rule == OriginalBuildingModels.Rule.Shared ? 1 : OriginalBuildingModels.OwnerLayers;
                var sets = new int[looks * layers][];
                bool any = false;
                for (int look = 0; look < looks; look++)
                {
                    for (int layer = 0; layer < layers; layer++)
                    {
                        if (layer >= OriginalBuildingModels.OriginalLayers)
                        {
                            int[] source = StyleOffsets(record, rule, look, layer, smokeOffsets);
                            sets[(look * layers) + layer] = StyleAttachPoints.Move(source, record, rule, look, layer, bank, shapes);
                            continue;
                        }

                        bool found = smokeOffsets.TryGetValue(OriginalBuildingModels.RecordOf(record, rule, look, layer), out int[] values);
                        sets[(look * layers) + layer] = found ? (int[])values.Clone() : new int[SmokeOffsetsReader.Values];
                        any |= found;
                    }
                }

                return any ? sets : null;
            }

            return null;
        }

        // The offsets of a new style's record: its source layer's, or the mean of the four original layers' (zero for a missing one).
        private static int[] StyleOffsets(int record, OriginalBuildingModels.Rule rule, int look, int layer, IReadOnlyDictionary<int, int[]> smokeOffsets)
        {
            int source = OriginalBuildingModels.StyleSourceLayer(OriginalBuildingModels.RecordOf(record, rule, look, 0), layer);
            var sum = new int[SmokeOffsetsReader.Values];
            int count = source >= 0 ? 1 : OriginalBuildingModels.OriginalLayers;
            for (int l = 0; l < OriginalBuildingModels.OriginalLayers; l++)
            {
                if ((source >= 0 && l != source) || !smokeOffsets.TryGetValue(OriginalBuildingModels.RecordOf(record, rule, look, l), out int[] values))
                {
                    continue;
                }

                for (int i = 0; i < sum.Length; i++)
                {
                    sum[i] += values[i];
                }
            }

            for (int i = 0; i < sum.Length; i++)
            {
                int half = sum[i] >= 0 ? count : -count; // a local: ?: after a computed operand miscompiles under IL2CPP
                sum[i] = ((2 * sum[i]) + half) / (2 * count); // rounded half away from zero, in integers
            }

            return sum;
        }

        private static BuildingDefinition Building(in OriginalBuildingTypes.Row row, Func<ConstantField, int> read, OriginalModelBank bank,
            OriginalShape[] shapes, IReadOnlyDictionary<int, int[]> smokeOffsets, ImportReport report)
        {
            int woodPoints = row.WoodConstant == null ? 0 : read(Field(row.WoodConstant, ConstantUnit.Wood, row.WoodDefault));
            var values = new BuildingDefinitionValues
            {
                WoodCost = woodPoints <= 0 ? 0 : System.Math.Max(1, (woodPoints + 99) / 100),
                MaxBuilders = row.MaxBuilders,
                FlattenBuilders = row.FlattenBuilders,
                FlattenStep = row.FlattenStep,
                WorkRadius = row.WorkRadius,
                StartWoodUnits = row.StartWoodUnits,
                Room = row.Room,
                Housing = row.HousingConstant == null ? row.HousingDefault : read(Field(row.HousingConstant, ConstantUnit.Count, row.HousingDefault)),
                SprogTurns = row.SprogConstant == null ? row.SprogDefault : read(Field(row.SprogConstant, ConstantUnit.Turns, row.SprogDefault)),
                SprogStartShort = (row.Roles & BuildingRoles.Sprog) != 0 ? HutSprogStartShort : 0,
                UpgradeTo = row.UpgradeModel == 0 ? null : OriginalModels.BuildingId(row.UpgradeModel),
                UpgradeTurns = row.UpgradeTurns,
                DamageLimit = row.DamageLimit,
                MapShadow = OriginalModels.BuildingMapShadow,
                Height = BuildingFacesImporter.Height(OriginalModels.BuildingId(row.Model), bank),
                LookFootprints = row.Footprint == OriginalModels.HutLookFootprints[0].Id ? HutLooks() : null,
                Faces = BuildingFacesImporter.Import(OriginalModels.BuildingId(row.Model), bank, shapes, report),
                SmokePoint = OriginalModels.SmokePoint(row.Model),
                AttachOffsets = AttachOffsets(OriginalModels.BuildingId(row.Model), smokeOffsets, bank, shapes),
                SettleStep = row.SettleStep,
                ExplodeLimit = row.ExplodeLimit,
                CanSink = row.CanSink,
                Footprint = row.Footprint,
                Roles = row.Roles,
                Info = row.Info,
                Trains = TrainsOf(row.Model),
            };
            VehicleWorkOf(row.Model, ref values);
            return new BuildingDefinition(OriginalModels.BuildingId(row.Model), values);
        }

        // What a vehicle hut makes and where: the vehicle, its work and exit point (boathouse 0x200 along the heading, balloon
        // hut 0x500 at heading − 0x200), the lift of a new balloon and of the workers (in the original: 70 / 116; a coastal
        // hut's boat sits on the water).
        private static void VehicleWorkOf(int model, ref BuildingDefinitionValues values)
        {
            switch (model)
            {
                case 13:
                    values.Makes = "boat";
                    values.ExitAhead = 0x200;
                    values.WorkerLift = 70;
                    values.ChannelEffect = "boat-hut-repair"; // no water access → effect 83
                    break;
                case 15:
                    values.Makes = "balloon";
                    values.ExitAhead = 0x500;
                    values.ExitTurn = -0x200;
                    values.ExitLift = 116;
                    values.WorkerLift = 116;
                    break;
            }
        }

        // The type a training building makes.
        private static string TrainsOf(int model)
        {
            switch (model)
            {
                case 5:
                    return "preacher";
                case 6:
                    return "spy";
                case 7:
                    return "warrior";
                case 8:
                    return "firewarrior";
                default:
                    return null;
            }
        }

        private static string[] HutLooks()
        {
            var ids = new string[OriginalModels.HutLookFootprints.Length];
            for (int i = 0; i < ids.Length; i++)
            {
                ids[i] = OriginalModels.HutLookFootprints[i].Id;
            }

            return ids;
        }

        private static FootprintDefinition OneCell(string id) => new FootprintDefinition(id, new[]
        {
            new FootprintShape(1, 1, default, default, default, default, null, new[] { FootprintCellFlags.Body }),
        });

        private static SpellDefinition Spell(int model, string name, int costDefault, int rangeDefault, string chargesName,
            int chargesDefault, int rechargeDefault, Func<ConstantField, int> read, ICollection<string> effects) =>
            new SpellDefinition(OriginalModels.SpellId(model),
                read(Field("SPELL_" + name, ConstantUnit.Mana, costDefault)),
                read(Field("SP_W_RANGE_" + name, ConstantUnit.WorldUnits, rangeDefault)),
                read(Field("SP_1_OFF_MAX_" + chargesName, ConstantUnit.Count, chargesDefault)),
                read(Field("SPELL_" + name + "_OPT_S", ConstantUnit.Seconds, rechargeDefault)), SpellImport.Values(model, effects));
    }
}
