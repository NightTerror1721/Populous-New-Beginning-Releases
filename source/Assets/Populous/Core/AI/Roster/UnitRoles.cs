using Populous.Data.Definitions;

namespace Populous.AI.Roster
{
    /// <summary>Role tests on <see cref="UnitRoleMask"/>.</summary>
    public static class UnitRoles
    {
        /// <summary>The mask of one role (None for roles above 15).</summary>
        public static UnitRoleMask Of(UnitRole role) => (int)role < 16 ? (UnitRoleMask)(1 << (int)role) : UnitRoleMask.None;

        /// <summary>True when <paramref name="role"/> is in <paramref name="mask"/>.</summary>
        public static bool Has(UnitRoleMask mask, UnitRole role) => (mask & Of(role)) != 0;
    }
}
