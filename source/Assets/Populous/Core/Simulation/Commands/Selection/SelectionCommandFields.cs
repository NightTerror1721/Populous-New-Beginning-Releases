using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Selection;

namespace Populous.Simulation.Commands.Selection
{
    /// <summary>Encoding helpers shared by the selection commands: packed coordinates, ids and modes that reject corrupt values.</summary>
    internal static class SelectionCommandFields
    {
        /// <summary>A mode value no handler accepts (what a corrupt field reads as).</summary>
        public const SelectionMode InvalidMode = (SelectionMode)byte.MaxValue;

        /// <summary>A unit id that names nothing alive (kind Unit, a generation never handed out).</summary>
        public static EntityId InvalidUnit => EntityId.Create(EntityKind.Unit, EntityId.MaxIndex, EntityId.MaxGeneration);

        /// <summary>Two 32-bit values in one field (high = x, low = z).</summary>
        public static long Pack(int x, int z) => ((long)x << 32) | (uint)z;

        /// <summary>The high half of a packed field.</summary>
        public static int High(long packed) => (int)(packed >> 32);

        /// <summary>The low half of a packed field.</summary>
        public static int Low(long packed) => unchecked((int)packed);

        /// <summary>A unit id from its raw value; <see cref="InvalidUnit"/> when the value is corrupt.</summary>
        public static EntityId ReadUnit(long raw) => EntityId.TryFromRaw(unchecked((ulong)raw), out EntityId unit) ? unit : InvalidUnit;

        /// <summary>A mode from its raw value; <see cref="InvalidMode"/> when out of range.</summary>
        public static SelectionMode ReadMode(long raw) => raw >= 0 && raw <= (long)SelectionMode.Toggle ? (SelectionMode)raw : InvalidMode;

        /// <summary>A command group from its raw value; 0 (no group, refused) when it does not fit an int.</summary>
        public static int ReadGroup(long raw) => raw >= 1 && raw <= int.MaxValue ? (int)raw : 0;

        /// <summary>
        /// The tribe a selection command acts for: always the origin's (plan F6, D3); a neutral origin (the engine) acts for
        /// no tribe, so its selection commands are refused.
        /// </summary>
        public static bool TryActingTribe(in CommandContext context, out TribeId tribe)
        {
            tribe = context.Origin.Tribe;
            return !tribe.IsNeutral;
        }

        /// <summary>Wraps a packed corner into a coordinate.</summary>
        public static WorldCoord ReadCoord(long packed) => WorldCoord.FromRaw(High(packed), Low(packed));
    }
}
