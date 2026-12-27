using System.Collections.Generic;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// The file names of the unit roles, in <see cref="UnitRole"/> order ("brave" … "angel-of-death"): the one list the
    /// definitions files and the pieces' selectors (<c>roles</c>, <c>notRoles</c>, <c>notOwnRoles</c>) both read.
    /// </summary>
    public static class UnitRoleNames
    {
        private static readonly string[] Names =
        {
            "brave", "warrior", "preacher", "spy", "firewarrior", "shaman", "wild", "creature", "angel-of-death",
        };

        /// <summary>Every role's name, index = the <see cref="UnitRole"/> value.</summary>
        public static IReadOnlyList<string> All => Names;
    }
}
