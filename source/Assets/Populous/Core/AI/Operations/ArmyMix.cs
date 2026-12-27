using Populous.Data.Definitions;

namespace Populous.AI.Operations
{
    /// <summary>
    /// Stand-in army doctrine until <c>army.mix</c> (characters, F15.9): how much of the soldier share each unit role gets,
    /// and which training building is built first (strategy bible O3: firewarriors first, then warriors). Firewarriors are
    /// built first to man the towers early; warriors still get the larger share (the bulk of a wave).
    /// </summary>
    internal static class ArmyMix
    {
        /// <summary>
        /// Share weight of a trained role (tribes trained as many spies and preachers as warriors, and the spies sat in huts
        /// with nothing to do): fighters first, spies a small share.
        /// </summary>
        public static int Weight(UnitRole role)
        {
            switch (role)
            {
                case UnitRole.Warrior:
                    return 4;
                case UnitRole.Firewarrior:
                    return 3;
                case UnitRole.Preacher:
                    return 2;
                case UnitRole.Spy:
                    return 1;
                default:
                    return 2;
            }
        }

        /// <summary>Build order of training buildings by the role they train (lower first; bible O3).</summary>
        public static int BuildRank(UnitRole role)
        {
            switch (role)
            {
                case UnitRole.Firewarrior:
                    return 0;
                case UnitRole.Warrior:
                    return 1;
                case UnitRole.Preacher:
                    return 2;
                case UnitRole.Spy:
                    return 4;
                default:
                    return 3;
            }
        }
    }
}
