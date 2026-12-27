using System;
using System.Collections.Generic;

namespace Populous.Formats.Constants
{
    /// <summary>
    /// The unit of every constant of the original <c>constant.dat</c>, so no value is ever used with the wrong unit. The
    /// percent tags come from the original's own constant table; the other units from the names, the file's comments and the
    /// code that uses them.
    /// </summary>
    public static class ConstantCatalog
    {
        private static readonly Dictionary<string, ConstantUnit> Units = new Dictionary<string, ConstantUnit>(StringComparer.Ordinal);
        private static readonly List<string> AllNames = new List<string>(256);

        static ConstantCatalog()
        {
            Entry[] entries =
            {
                new Entry("SW_BLAST_DAMAGE", ConstantUnit.Damage),
                new Entry("SW_FIRE_RATE", ConstantUnit.Turns),
                new Entry("SW_BLAST_DAMAGE_TOWER", ConstantUnit.Damage),
                new Entry("MAX_MANA", ConstantUnit.Mana),
                new Entry("START_MANA", ConstantUnit.Mana),
                new Entry("NEAR_BLDG_CELLS", ConstantUnit.Cells),
                new Entry("INVISIBLE_COUNT_X8", ConstantUnit.TurnsTimes8),
                new Entry("HYPNO_COUNT_X8", ConstantUnit.TurnsTimes8),
                new Entry("SHIELD_COUNT_X8", ConstantUnit.TurnsTimes8),
                new Entry("SW_BLDG_DAMAGE_DELAY", ConstantUnit.Turns),
                new Entry("PREACHEE_CONV_FREQ", ConstantUnit.Turns),
                new Entry("PREACHEE_CONV_CHANCE", ConstantUnit.Count),
                new Entry("DME_RESTORE_TIME", ConstantUnit.Turns),
                new Entry("AOD_KILL_COUNT", ConstantUnit.Count),
                new Entry("AOD_DURATION", ConstantUnit.Turns),
                new Entry("BLOODLUST_COUNT_X8", ConstantUnit.TurnsTimes8),
                new Entry("HUMAN_MANA_ADJUST", ConstantUnit.Percent),
                new Entry("COMPUTER_MANA_ADJUST", ConstantUnit.Percent),
                new Entry("SHAMEN_DEAD_MANA_%_LOST", ConstantUnit.Percent),
                new Entry("SHAMEN_DEAD_MANA_%_GAIN", ConstantUnit.Percent),
                new Entry("HYPNO_NUM_PEOPLE", ConstantUnit.Count),
                new Entry("LIGHTNING_NUM_KILLS", ConstantUnit.Count),
                new Entry("INVIS_NUM_PEOPLE", ConstantUnit.Count),
                new Entry("SHIELD_NUM_PEOPLE", ConstantUnit.Count),
                new Entry("BLOODLUST_NUM_PEOPLE", ConstantUnit.Count),
                new Entry("MANA_F_BRAVE", ConstantUnit.Mana),
                new Entry("MANA_F_WARR", ConstantUnit.Mana),
                new Entry("MANA_F_SPY", ConstantUnit.Mana),
                new Entry("MANA_F_PREACH", ConstantUnit.Mana),
                new Entry("MANA_F_SWARR", ConstantUnit.Mana),
                new Entry("MANA_F_SHAMEN", ConstantUnit.Mana),
                new Entry("SPELL_BLAST", ConstantUnit.Mana),
                new Entry("SPELL_BOLT", ConstantUnit.Mana),
                new Entry("SPELL_WWIND", ConstantUnit.Mana),
                new Entry("SPELL_PLAGUE", ConstantUnit.Mana),
                new Entry("SPELL_INVIS", ConstantUnit.Mana),
                new Entry("SPELL_FIREST", ConstantUnit.Mana),
                new Entry("SPELL_HYPNO", ConstantUnit.Mana),
                new Entry("SPELL_GARMY", ConstantUnit.Mana),
                new Entry("SPELL_EROSION", ConstantUnit.Mana),
                new Entry("SPELL_SWAMP", ConstantUnit.Mana),
                new Entry("SPELL_LBRIDGE", ConstantUnit.Mana),
                new Entry("SPELL_AOD", ConstantUnit.Mana),
                new Entry("SPELL_QUAKE", ConstantUnit.Mana),
                new Entry("SPELL_FLATTEN", ConstantUnit.Mana),
                new Entry("SPELL_VOLCANO", ConstantUnit.Mana),
                new Entry("SPELL_CONVERT_WILD", ConstantUnit.Mana),
                new Entry("SPELL_SHIELD", ConstantUnit.Mana),
                new Entry("SP_W_RANGE_BLAST", ConstantUnit.WorldUnits),
                new Entry("SP_W_RANGE_BOLT", ConstantUnit.WorldUnits),
                new Entry("SP_W_RANGE_WWIND", ConstantUnit.WorldUnits),
                new Entry("SP_W_RANGE_PLAGUE", ConstantUnit.WorldUnits),
                new Entry("SP_W_RANGE_INVIS", ConstantUnit.WorldUnits),
                new Entry("SP_W_RANGE_FIREST", ConstantUnit.WorldUnits),
                new Entry("SP_W_RANGE_HYPNO", ConstantUnit.WorldUnits),
                new Entry("SP_W_RANGE_GARMY", ConstantUnit.WorldUnits),
                new Entry("SP_W_RANGE_EROSION", ConstantUnit.WorldUnits),
                new Entry("SP_W_RANGE_SWAMP", ConstantUnit.WorldUnits),
                new Entry("SP_W_RANGE_LBRIDGE", ConstantUnit.WorldUnits),
                new Entry("SP_W_RANGE_AOD", ConstantUnit.WorldUnits),
                new Entry("SP_W_RANGE_QUAKE", ConstantUnit.WorldUnits),
                new Entry("SP_W_RANGE_FLATTEN", ConstantUnit.WorldUnits),
                new Entry("SP_W_RANGE_VOLCANO", ConstantUnit.WorldUnits),
                new Entry("SP_W_RANGE_CONVERT_WILD", ConstantUnit.WorldUnits),
                new Entry("SP_W_RANGE_SHIELD", ConstantUnit.WorldUnits),
                new Entry("SP_W_RANGE_BLOODLUST", ConstantUnit.WorldUnits),
                new Entry("SP_W_RANGE_TELEPORT", ConstantUnit.WorldUnits),
                new Entry("SPELL_BLAST_OPT_S", ConstantUnit.Seconds),
                new Entry("SPELL_BOLT_OPT_S", ConstantUnit.Seconds),
                new Entry("SPELL_WWIND_OPT_S", ConstantUnit.Seconds),
                new Entry("SPELL_PLAGUE_OPT_S", ConstantUnit.Seconds),
                new Entry("SPELL_INVIS_OPT_S", ConstantUnit.Seconds),
                new Entry("SPELL_FIREST_OPT_S", ConstantUnit.Seconds),
                new Entry("SPELL_HYPNO_OPT_S", ConstantUnit.Seconds),
                new Entry("SPELL_GARMY_OPT_S", ConstantUnit.Seconds),
                new Entry("SPELL_EROSION_OPT_S", ConstantUnit.Seconds),
                new Entry("SPELL_SWAMP_OPT_S", ConstantUnit.Seconds),
                new Entry("SPELL_LBRIDGE_OPT_S", ConstantUnit.Seconds),
                new Entry("SPELL_AOD_OPT_S", ConstantUnit.Seconds),
                new Entry("SPELL_QUAKE_OPT_S", ConstantUnit.Seconds),
                new Entry("SPELL_FLATTEN_OPT_S", ConstantUnit.Seconds),
                new Entry("SPELL_VOLCANO_OPT_S", ConstantUnit.Seconds),
                new Entry("SPELL_ARMAGEDDON_OPT_S", ConstantUnit.Seconds),
                new Entry("SPELL_CONVERT_WILD_OPT_S", ConstantUnit.Seconds),
                new Entry("SPELL_SHIELD_OPT_S", ConstantUnit.Seconds),
                new Entry("SPELL_BLOODLUST_OPT_S", ConstantUnit.Seconds),
                new Entry("SPELL_TELEPORT_OPT_S", ConstantUnit.Seconds),
                new Entry("LIFE_BRAVE", ConstantUnit.Health),
                new Entry("LIFE_WARR", ConstantUnit.Health),
                new Entry("LIFE_SPY", ConstantUnit.Health),
                new Entry("LIFE_PREACH", ConstantUnit.Health),
                new Entry("LIFE_SWARR", ConstantUnit.Health),
                new Entry("LIFE_SHAMEN", ConstantUnit.Health),
                new Entry("LIFE_AOD", ConstantUnit.Health),
                new Entry("SW_BLAST_DAMAGE_WARR", ConstantUnit.Percent),
                new Entry("MANA_F_TRAINING", ConstantUnit.Percent),
                new Entry("MANA_F_HOUSED", ConstantUnit.Percent),
                new Entry("MANA_F_WORKING", ConstantUnit.Percent),
                new Entry("MANA_F_HUT_LEVEL_1", ConstantUnit.Percent),
                new Entry("MANA_F_HUT_LEVEL_2", ConstantUnit.Percent),
                new Entry("MANA_F_HUT_LEVEL_3", ConstantUnit.Percent),
                new Entry("WALK_ALT_DIFF2", ConstantUnit.Height),
                new Entry("BUILD_ALT_DIFF2", ConstantUnit.Height),
                new Entry("CONV_BRAVE", ConstantUnit.Count),
                new Entry("CONV_WARR", ConstantUnit.Count),
                new Entry("CONV_SPY", ConstantUnit.Count),
                new Entry("CONV_PREACH", ConstantUnit.Count),
                new Entry("CONV_SWARR", ConstantUnit.Count),
                new Entry("HUT1_SPROG_TIME", ConstantUnit.Turns),
                new Entry("HUT2_SPROG_TIME", ConstantUnit.Turns),
                new Entry("HUT3_SPROG_TIME", ConstantUnit.Turns),
                new Entry("TREE1_WOOD_VALUE", ConstantUnit.Wood),
                new Entry("TREE2_WOOD_VALUE", ConstantUnit.Wood),
                new Entry("TREE3_WOOD_VALUE", ConstantUnit.Wood),
                new Entry("TREE4_WOOD_VALUE", ConstantUnit.Wood),
                new Entry("TREE5_WOOD_VALUE", ConstantUnit.Wood),
                new Entry("TREE6_WOOD_VALUE", ConstantUnit.Wood),
                new Entry("TREE1_WOOD_GROW", ConstantUnit.Wood),
                new Entry("TREE2_WOOD_GROW", ConstantUnit.Wood),
                new Entry("TREE3_WOOD_GROW", ConstantUnit.Wood),
                new Entry("TREE4_WOOD_GROW", ConstantUnit.Wood),
                new Entry("TREE5_WOOD_GROW", ConstantUnit.Wood),
                new Entry("TREE6_WOOD_GROW", ConstantUnit.Wood),
                new Entry("WOOD_BRAVE", ConstantUnit.Wood),
                new Entry("WOOD_WARR", ConstantUnit.Wood),
                new Entry("WOOD_PREACH", ConstantUnit.Wood),
                new Entry("WOOD_SWARR", ConstantUnit.Wood),
                new Entry("WOOD_HUT_1", ConstantUnit.Wood),
                new Entry("WOOD_HUT_2", ConstantUnit.Wood),
                new Entry("WOOD_HUT_3", ConstantUnit.Wood),
                new Entry("WOOD_DRUM_TOWER", ConstantUnit.Wood),
                new Entry("WOOD_TEMPLE", ConstantUnit.Wood),
                new Entry("WOOD_SPY_HUT", ConstantUnit.Wood),
                new Entry("WOOD_WARRIOR", ConstantUnit.Wood),
                new Entry("WOOD_SUPER", ConstantUnit.Wood),
                new Entry("WOOD_RECONV", ConstantUnit.Wood),
                new Entry("WOOD_BOAT_1", ConstantUnit.Wood),
                new Entry("WOOD_AIR_1", ConstantUnit.Wood),
                new Entry("MAX_POP_VALUE__HUT_1", ConstantUnit.Count),
                new Entry("MAX_POP_VALUE__HUT_2", ConstantUnit.Count),
                new Entry("MAX_POP_VALUE__HUT_3", ConstantUnit.Count),
                new Entry("WOOD_VEHICLE_BOAT1", ConstantUnit.Wood),
                new Entry("WOOD_VEHICLE_AIRSHIP_1", ConstantUnit.Wood),
                new Entry("FIGHT_DAMAGE_BRAVE", ConstantUnit.Damage),
                new Entry("FIGHT_DAMAGE_WARR", ConstantUnit.Damage),
                new Entry("FIGHT_DAMAGE_SPY", ConstantUnit.Damage),
                new Entry("FIGHT_DAMAGE_PREACH", ConstantUnit.Damage),
                new Entry("FIGHT_DAMAGE_SWARR", ConstantUnit.Damage),
                new Entry("SPROG%_POP_BAND_00_04%", ConstantUnit.Percent),
                new Entry("SPROG%_POP_BAND_05_09%", ConstantUnit.Percent),
                new Entry("SPROG%_POP_BAND_10_14%", ConstantUnit.Percent),
                new Entry("SPROG%_POP_BAND_15_19%", ConstantUnit.Percent),
                new Entry("SPROG%_POP_BAND_20_24%", ConstantUnit.Percent),
                new Entry("SPROG%_POP_BAND_25_29%", ConstantUnit.Percent),
                new Entry("SPROG%_POP_BAND_30_34%", ConstantUnit.Percent),
                new Entry("SPROG%_POP_BAND_35_39%", ConstantUnit.Percent),
                new Entry("SPROG%_POP_BAND_40_44%", ConstantUnit.Percent),
                new Entry("SPROG%_POP_BAND_45_49%", ConstantUnit.Percent),
                new Entry("SPROG%_POP_BAND_50_54%", ConstantUnit.Percent),
                new Entry("SPROG%_POP_BAND_55_59%", ConstantUnit.Percent),
                new Entry("SPROG%_POP_BAND_60_64%", ConstantUnit.Percent),
                new Entry("SPROG%_POP_BAND_65_69%", ConstantUnit.Percent),
                new Entry("SPROG%_POP_BAND_70_74%", ConstantUnit.Percent),
                new Entry("SPROG%_POP_BAND_75_79%", ConstantUnit.Percent),
                new Entry("SPROG%_POP_BAND_80_84%", ConstantUnit.Percent),
                new Entry("SPROG%_POP_BAND_85_89%", ConstantUnit.Percent),
                new Entry("SPROG%_POP_BAND_90_94%", ConstantUnit.Percent),
                new Entry("SPROG%_POP_BAND_95_99%", ConstantUnit.Percent),
                new Entry("SWARM_PERSON_DAMAGE", ConstantUnit.Damage),
                new Entry("LAND_BRIDGE_MAX_CHANGE", ConstantUnit.Height),
                new Entry("BRAVE_DT_RADIUS", ConstantUnit.Cells),
                new Entry("WARRIOR_DT_RADIUS", ConstantUnit.Cells),
                new Entry("RELIGIOUS_DT_RADIUS", ConstantUnit.Cells),
                new Entry("SPY_DT_RADIUS", ConstantUnit.Cells),
                new Entry("SUPER_WARRIOR_DT_RADIUS", ConstantUnit.Cells),
                new Entry("MEDICINE_MAN_DT_RADIUS", ConstantUnit.Cells),
                new Entry("ALT_BAND_0_SPELL_INCR", ConstantUnit.Percent),
                new Entry("ALT_BAND_1_SPELL_INCR", ConstantUnit.Percent),
                new Entry("ALT_BAND_2_SPELL_INCR", ConstantUnit.Percent),
                new Entry("ALT_BAND_3_SPELL_INCR", ConstantUnit.Percent),
                new Entry("ALT_BAND_4_SPELL_INCR", ConstantUnit.Percent),
                new Entry("ALT_BAND_5_SPELL_INCR", ConstantUnit.Percent),
                new Entry("ALT_BAND_6_SPELL_INCR", ConstantUnit.Percent),
                new Entry("ALT_BAND_7_SPELL_INCR", ConstantUnit.Percent),
                new Entry("ALT_BAND_0_SUPER_INCR", ConstantUnit.Percent),
                new Entry("ALT_BAND_1_SUPER_INCR", ConstantUnit.Percent),
                new Entry("ALT_BAND_2_SUPER_INCR", ConstantUnit.Percent),
                new Entry("ALT_BAND_3_SUPER_INCR", ConstantUnit.Percent),
                new Entry("ALT_BAND_4_SUPER_INCR", ConstantUnit.Percent),
                new Entry("ALT_BAND_5_SUPER_INCR", ConstantUnit.Percent),
                new Entry("ALT_BAND_6_SUPER_INCR", ConstantUnit.Percent),
                new Entry("ALT_BAND_7_SUPER_INCR", ConstantUnit.Percent),
                new Entry("FIRESTORM_DURATION", ConstantUnit.Turns),
                new Entry("SP_1_OFF_MAX_BLAST", ConstantUnit.Count),
                new Entry("SP_1_OFF_MAX_BOLT", ConstantUnit.Count),
                new Entry("SP_1_OFF_MAX_WWIND", ConstantUnit.Count),
                new Entry("SP_1_OFF_MAX_PLAGUE", ConstantUnit.Count),
                new Entry("SP_1_OFF_MAX_INVIS", ConstantUnit.Count),
                new Entry("SP_1_OFF_MAX_FIREST", ConstantUnit.Count),
                new Entry("SP_1_OFF_MAX_HYPNO", ConstantUnit.Count),
                new Entry("SP_1_OFF_MAX_GARMY", ConstantUnit.Count),
                new Entry("SP_1_OFF_MAX_EROSION", ConstantUnit.Count),
                new Entry("SP_1_OFF_MAX_SWAMP", ConstantUnit.Count),
                new Entry("SP_1_OFF_MAX_LBRIDGE", ConstantUnit.Count),
                new Entry("SP_1_OFF_MAX_AOD", ConstantUnit.Count),
                new Entry("SP_1_OFF_MAX_QUAKE", ConstantUnit.Count),
                new Entry("SP_1_OFF_MAX_FLATTEN", ConstantUnit.Count),
                new Entry("SP_1_OFF_MAX_VOLCANO", ConstantUnit.Count),
                new Entry("SP_1_OFF_MAX_CONVERT", ConstantUnit.Count),
                new Entry("SP_1_OFF_MAX_SHIELD", ConstantUnit.Count),
                new Entry("SP_1_OFF_MAX_BLOODLUST", ConstantUnit.Count),
                new Entry("SP_1_OFF_MAX_TELEPORT", ConstantUnit.Count),
                new Entry("LSME_DURATION_SECS", ConstantUnit.Seconds),
                new Entry("SPY_DISGUISE_DELAY", ConstantUnit.TurnMask),
                new Entry("TRAIN_MANA_BAND_00_03", ConstantUnit.Percent),
                new Entry("TRAIN_MANA_BAND_04_07", ConstantUnit.Percent),
                new Entry("TRAIN_MANA_BAND_08_11", ConstantUnit.Percent),
                new Entry("TRAIN_MANA_BAND_12_15", ConstantUnit.Percent),
                new Entry("TRAIN_MANA_BAND_16_20", ConstantUnit.Percent),
                new Entry("TRAIN_MANA_BAND_21+", ConstantUnit.Percent),
                new Entry("HUMAN_TRAIN_MANA_WARR", ConstantUnit.Mana),
                new Entry("HUMAN_TRAIN_MANA_SPY", ConstantUnit.Mana),
                new Entry("HUMAN_TRAIN_MANA_PREACH", ConstantUnit.Mana),
                new Entry("HUMAN_TRAIN_MANA_SWARR", ConstantUnit.Mana),
                new Entry("CP_TRAIN_MANA_WARR", ConstantUnit.Mana),
                new Entry("CP_TRAIN_MANA_SPY", ConstantUnit.Mana),
                new Entry("CP_TRAIN_MANA_PREACH", ConstantUnit.Mana),
                new Entry("CP_TRAIN_MANA_SWARR", ConstantUnit.Mana),
                new Entry("MULTIPLE_SELECT_NUM", ConstantUnit.Count),
                new Entry("BRAVE_SPEED", ConstantUnit.WorldUnitsPerTurn),
                new Entry("WARRIOR_SPEED", ConstantUnit.WorldUnitsPerTurn),
                new Entry("RELIGIOUS_SPEED", ConstantUnit.WorldUnitsPerTurn),
                new Entry("SPY_SPEED", ConstantUnit.WorldUnitsPerTurn),
                new Entry("SUPER_WARRIOR_SPEED", ConstantUnit.WorldUnitsPerTurn),
                new Entry("MEDICINE_MAN_SPEED", ConstantUnit.WorldUnitsPerTurn),
                new Entry("LAND_BRIDGE_DURATION", ConstantUnit.Turns),
                new Entry("BLOODLUST_DAMAGE_X", ConstantUnit.Count),
                new Entry("BLOODLUST_HEALTH_X", ConstantUnit.Count),
                new Entry("BLOODLUST_SW_BLAST_X", ConstantUnit.Count),
                new Entry("HUMAN_REINC_START_DELAY", ConstantUnit.Turns),
                new Entry("VEHICLE_LIFE_BOAT", ConstantUnit.Health),
                new Entry("VEHICLE_LIFE_BALLOON", ConstantUnit.Health),
                new Entry("CONV_SUPER", ConstantUnit.Count),
                new Entry("WOOD_SHAMAN", ConstantUnit.Wood),
                new Entry("SW_BLAST_RATE_TOWER", ConstantUnit.Turns),
                new Entry("CONV_TEMPLE", ConstantUnit.Count),
                new Entry("CONV_WARRIOR", ConstantUnit.Count),
                new Entry("MANA_UPDATE_FREQ", ConstantUnit.TurnMask),
                new Entry("CONV_RECONV", ConstantUnit.Count),
                new Entry("TRIGGER_REACTIVATE_TIME", ConstantUnit.Turns),
                new Entry("SP_1_OFF_MAX_ARMAGEDDON", ConstantUnit.Count),
                new Entry("WOOD_SPY", ConstantUnit.Wood),
                new Entry("FIGHT_DAMAGE_SHAMAN", ConstantUnit.Damage),
                new Entry("BLAST_DAMAGE_AOD", ConstantUnit.Damage),
            };

            for (int i = 0; i < entries.Length; i++)
            {
                Units.Add(entries[i].Name, entries[i].Unit);
                AllNames.Add(entries[i].Name);
            }
        }

        /// <summary>Every catalogued name (without the <c>P3CONST_</c> prefix), in the order of the original's table.</summary>
        public static IReadOnlyList<string> Names => AllNames;

        /// <summary>The unit of a constant.</summary>
        public static bool TryGetUnit(string name, out ConstantUnit unit)
        {
            if (name != null && Units.TryGetValue(name, out unit))
            {
                return true;
            }

            unit = ConstantUnit.Count;
            return false;
        }

        /// <summary>The unit of a constant.</summary>
        /// <exception cref="KeyNotFoundException">The name is not catalogued.</exception>
        public static ConstantUnit UnitOf(string name)
        {
            if (!TryGetUnit(name, out ConstantUnit unit))
            {
                throw new KeyNotFoundException("constant " + name + " has no catalogued unit");
            }

            return unit;
        }

        private readonly struct Entry
        {
            public Entry(string name, ConstantUnit unit)
            {
                Name = name;
                Unit = unit;
            }

            public string Name { get; }

            public ConstantUnit Unit { get; }
        }
    }
}
