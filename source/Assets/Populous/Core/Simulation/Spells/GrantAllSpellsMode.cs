namespace Populous.Simulation.Spells
{
    /// <summary>What <see cref="GrantAllSpellsCommand"/> does (the console's <c>spell.grant-all [infinite|off]</c>).</summary>
    public enum GrantAllSpellsMode : byte
    {
        /// <summary>Every enabled spell available with its full charges, and the mana pool full.</summary>
        Grant = 0,

        /// <summary>As <see cref="Grant"/>, and the infinite-spells cheat on: nothing is paid until it is turned off.</summary>
        Infinite = 1,

        /// <summary>The infinite-spells cheat off (what was granted stays).</summary>
        Off = 2,
    }
}
