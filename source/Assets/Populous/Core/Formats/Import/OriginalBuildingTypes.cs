using Populous.Data.Definitions;

namespace Populous.Formats.Import
{
    /// <summary>
    /// The shape is the object's heading-0 shape.
    /// </summary>
    internal static class OriginalBuildingTypes
    {
        /// <summary>The imported kinds, in model order. Reconversion, wall, gate, boathouse-2, balloon-hut-2 and the guard post are dropped.</summary>
        internal static readonly Row[] Rows =
        {
            new Row(1, "hut", 39, "WOOD_HUT_1", 300, 6, 1, 6, 3, 256, 2000, 2, 2400, "MAX_POP_VALUE__HUT_1", 3, "HUT1_SPROG_TIME", 600, 40, 2, 200, true,
                BuildingRoles.Housing | BuildingRoles.Sprog | BuildingRoles.AutoOccupy,
                InfoModules.Occupants | InfoModules.GrowthBar | InfoModules.UpgradeBar | InfoModules.OwnerIcon),
            new Row(2, "hut", 39, "WOOD_HUT_2", 300, 8, 1, 8, 4, 256, 2000, 3, 2400, "MAX_POP_VALUE__HUT_2", 5, "HUT2_SPROG_TIME", 500, 24, 2, 200, true,
                BuildingRoles.Housing | BuildingRoles.Sprog | BuildingRoles.AutoOccupy,
                InfoModules.Occupants | InfoModules.GrowthBar | InfoModules.UpgradeBar | InfoModules.OwnerIcon),
            new Row(3, "hut", 39, "WOOD_HUT_3", 300, 10, 1, 10, 5, 256, 2000, 0, 0, "MAX_POP_VALUE__HUT_3", 7, "HUT3_SPROG_TIME", 400, 24, 2, 200, true,
                BuildingRoles.Housing | BuildingRoles.Sprog | BuildingRoles.AutoOccupy,
                InfoModules.Occupants | InfoModules.GrowthBar | InfoModules.OwnerIcon),
            new Row(4, "tower", 1, "WOOD_DRUM_TOWER", 900, 12, 1, 8, 1, 32, 2000, 0, 0, null, 0, null, 0, 24, 2, 200, true,
                BuildingRoles.AutoOccupy | BuildingRoles.Garrison | BuildingRoles.NearExempt, InfoModules.Occupants | InfoModules.OwnerIcon),
            new Row(5, "temple", 55, "WOOD_TEMPLE", 900, 20, 1, 16, 1, 512, 2000, 0, 0, null, 0, null, 0, 24, 2, 200, true,
                BuildingRoles.Training | BuildingRoles.DoorQueue, InfoModules.Occupants | InfoModules.TrainingBar | InfoModules.OwnerIcon),
            new Row(6, "spy", 5, "WOOD_SPY_HUT", 1100, 16, 1, 11, 1, 512, 2000, 0, 0, null, 0, null, 0, 24, 2, 200, true,
                BuildingRoles.Training | BuildingRoles.DoorQueue, InfoModules.Occupants | InfoModules.TrainingBar | InfoModules.OwnerIcon),
            new Row(7, "warrior", 9, "WOOD_WARRIOR", 800, 16, 1, 11, 1, 512, 2000, 0, 0, null, 0, null, 0, 24, 2, 200, true,
                BuildingRoles.Training | BuildingRoles.DoorQueue, InfoModules.Occupants | InfoModules.TrainingBar | InfoModules.OwnerIcon),
            new Row(8, "firewarrior", 35, "WOOD_SUPER", 1100, 16, 1, 11, 1, 512, 2000, 0, 0, null, 0, null, 0, 24, 2, 200, true,
                BuildingRoles.Training | BuildingRoles.DoorQueue, InfoModules.Occupants | InfoModules.TrainingBar | InfoModules.OwnerIcon),
            new Row(13, "boathouse", 43, "WOOD_BOAT_1", 1100, 16, 1, 8, 4, 256, 2000, 0, 0, null, 0, null, 0, 24, 2, 200, true,
                BuildingRoles.Vehicles | BuildingRoles.Coastal | BuildingRoles.DoorQueue, InfoModules.Occupants | InfoModules.VehicleWood | InfoModules.OwnerIcon),
            new Row(15, "balloon-hut", 47, "WOOD_AIR_1", 1100, 16, 1, 8, 6, 256, 2000, 0, 0, null, 0, null, 0, 24, 2, 200, true,
                BuildingRoles.Vehicles | BuildingRoles.DoorQueue, InfoModules.Occupants | InfoModules.VehicleWood | InfoModules.OwnerIcon),
            new Row(18, "vault", 59, null, 0, 0, 0, 0, 0, 0, 0, 0, 0, null, 0, null, 0, 0, 1024, 2048, false,
                BuildingRoles.LevelOnly | BuildingRoles.Fireproof | BuildingRoles.LevelGround | BuildingRoles.WorshipSite, InfoModules.Worship),
            new Row(19, "prison", 15, null, 0, 0, 0, 0, 1, 360, 22000, 0, 0, null, 0, null, 0, 0, 1024, 2048, false,
                BuildingRoles.LevelOnly | BuildingRoles.Fireproof | BuildingRoles.LevelGround | BuildingRoles.Prison, InfoModules.Prisoners),
        };

        /// <summary>One imported kind.</summary>
        internal readonly struct Row
        {
            internal Row(int model, string footprint, int shape, string woodConstant, int woodDefault, int maxBuilders, int startWoodUnits,
                int flattenBuilders, int room, int workRadius, int damageLimit, int upgradeModel, int upgradeTurns, string housingConstant,
                int housingDefault, string sprogConstant, int sprogDefault, int flattenStep, int settleStep, int explodeLimit, bool canSink,
                BuildingRoles roles, InfoModules info)
            {
                Model = model;
                Footprint = footprint;
                Shape = shape;
                WoodConstant = woodConstant;
                WoodDefault = woodDefault;
                MaxBuilders = maxBuilders;
                StartWoodUnits = startWoodUnits;
                FlattenBuilders = flattenBuilders;
                Room = room;
                WorkRadius = workRadius;
                DamageLimit = damageLimit;
                UpgradeModel = upgradeModel;
                UpgradeTurns = upgradeTurns;
                HousingConstant = housingConstant;
                HousingDefault = housingDefault;
                SprogConstant = sprogConstant;
                SprogDefault = sprogDefault;
                FlattenStep = flattenStep;
                SettleStep = settleStep;
                ExplodeLimit = explodeLimit;
                CanSink = canSink;
                Roles = roles;
                Info = info;
            }

            internal int Model { get; }

            internal string Footprint { get; }

            internal int Shape { get; }

            internal string WoodConstant { get; }

            internal int WoodDefault { get; }

            internal int MaxBuilders { get; }

            internal int StartWoodUnits { get; }

            internal int FlattenBuilders { get; }

            internal int Room { get; }

            internal int WorkRadius { get; }

            internal int DamageLimit { get; }

            internal int UpgradeModel { get; }

            internal int UpgradeTurns { get; }

            internal string HousingConstant { get; }

            internal int HousingDefault { get; }

            internal string SprogConstant { get; }

            internal int SprogDefault { get; }

            internal int FlattenStep { get; }

            internal int SettleStep { get; }

            internal int ExplodeLimit { get; }

            internal bool CanSink { get; }

            internal BuildingRoles Roles { get; }

            internal InfoModules Info { get; }
        }
    }
}
