namespace Populous.Formats.Constants
{
    /// <summary>What a constant of <c>constant.dat</c> counts. Drives the conversion when definitions are built.</summary>
    public enum ConstantUnit : byte
    {
        /// <summary>People, shots, kills, charges and other plain numbers.</summary>
        Count = 0,

        /// <summary>Mana.</summary>
        Mana = 1,

        /// <summary>Health points.</summary>
        Health = 2,

        /// <summary>Wood.</summary>
        Wood = 3,

        /// <summary>Distances in world units (512 per cell).</summary>
        WorldUnits = 4,

        /// <summary>Radii given in cells.</summary>
        Cells = 5,

        /// <summary>Speeds: world units moved per original game turn.</summary>
        WorldUnitsPerTurn = 6,

        /// <summary>Durations in original game turns (12 per second).</summary>
        Turns = 7,

        /// <summary>Durations in units of 8 original turns ("_X8" names).</summary>
        TurnsTimes8 = 8,

        /// <summary>(2^n) − 1 masks meaning "every 2^n turns".</summary>
        TurnMask = 9,

        /// <summary>Seconds (<c>*_OPT_S</c>, <c>*_SECS</c>).</summary>
        Seconds = 10,

        /// <summary>A percentage, written as whole percent; the game stores it as an 8.8 fraction (× 256 / 100).</summary>
        Percent = 11,

        /// <summary>Altitude values and differences.</summary>
        Height = 12,

        /// <summary>Damage points.</summary>
        Damage = 13,
    }
}
