namespace Populous.Data.Definitions
{
    /// <summary>
    /// The part a spell plays in an attack (design catalogue <c>spells</c>, SpellPlan of the Military module). File names:
    /// <c>release</c>, <c>opener</c>, <c>support</c>, <c>buff</c>, <c>route</c>, <c>economy</c>.
    /// </summary>
    public enum AiSpellRole : byte
    {
        /// <summary>Not used in attacks.</summary>
        None = 0,
        /// <summary>Let loose on the enemy and left to work (angel of death, ghost army, teleport).</summary>
        Release = 1,
        /// <summary>Breaks the defence before the troops go in (firestorm, earthquake, erosion, volcano).</summary>
        Opener = 2,
        /// <summary>Cast during the fight next to own troops (blast, lightning, plague, swamp, hypnotism).</summary>
        Support = 3,
        /// <summary>Makes own troops stronger before the attack (shield, bloodlust, invisibility).</summary>
        Buff = 4,
        /// <summary>Opens a way to the enemy (land bridge).</summary>
        Route = 5,
        /// <summary>Grows the tribe (convert).</summary>
        Economy = 6,
        /// <summary>Ends the match in one stroke (armageddon): cast only when the forecast says the tribe wins (Spells, ArmageddonAdvisor).</summary>
        Endgame = 7,
    }
}
