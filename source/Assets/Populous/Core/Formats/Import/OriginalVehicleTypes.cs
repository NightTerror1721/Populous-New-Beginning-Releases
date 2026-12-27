using System;
using Populous.Data.Definitions;
using Populous.Formats.Constants;

namespace Populous.Formats.Import
{
    /// <summary>
    /// The record's life and wood cost are overridden by <c>VEHICLE_LIFE_BOAT</c> / <c>_BALLOON</c> and
    /// <c>WOOD_VEHICLE_BOAT1</c> / <c>WOOD_VEHICLE_AIRSHIP_1</c>; capacity (in the original: 5 / 2) and the seat set come from
    /// the original (the 1.5's <c>MaxNumOccupants</c> agrees).
    /// </summary>
    internal static class OriginalVehicleTypes
    {
        /// <summary>The record's life before <c>constant.dat</c>.</summary>
        internal const int ExeLife = 8000;

        /// <summary>The boat's wood before <c>constant.dat</c>.</summary>
        internal const int ExeBoatWood = 600;

        /// <summary>The balloon's wood before <c>constant.dat</c>.</summary>
        internal const int ExeBalloonWood = 1000;

        /// <summary>The two vehicles with the constants read by <paramref name="read"/>; wood in units (÷ 100, rounded up).</summary>
        internal static VehicleDefinition[] Import(Func<ConstantField, int> read)
        {
            int boatLife = read(DefinitionsImporter.Field("VEHICLE_LIFE_BOAT", ConstantUnit.Health, ExeLife));
            int balloonLife = read(DefinitionsImporter.Field("VEHICLE_LIFE_BALLOON", ConstantUnit.Health, ExeLife));
            int boatWood = read(DefinitionsImporter.Field("WOOD_VEHICLE_BOAT1", ConstantUnit.Wood, ExeBoatWood));
            int balloonWood = read(DefinitionsImporter.Field("WOOD_VEHICLE_AIRSHIP_1", ConstantUnit.Wood, ExeBalloonWood));
            return new[]
            {
                VehicleDefinition.OriginalBoat(boatLife, WoodUnits(boatWood)),
                VehicleDefinition.OriginalBalloon(balloonLife, WoodUnits(balloonWood)),
            };
        }

        private static int WoodUnits(int points) => points <= 0 ? 0 : Math.Max(1, (points + 99) / 100);
    }
}
