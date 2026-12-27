using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Data.Definitions;
using Populous.Data.Levels;
using Populous.Simulation.Definitions;

namespace Populous.Simulation.Spells
{
    /// <summary>Every tribe's spells, read only (what presentation, UI and the console see of <see cref="SpellBook"/>).</summary>
    public interface ISpellBookView
    {
        /// <inheritdoc cref="SpellBook.SpellCount"/>
        int SpellCount { get; }

        /// <inheritdoc cref="SpellBook.CampaignGrants"/>
        IReadOnlyList<(TribeId Tribe, string Spell)> CampaignGrants { get; }

        /// <inheritdoc cref="SpellBook.State"/>
        ref readonly TribeSpellState State(TribeId tribe, int spell);

        /// <inheritdoc cref="SpellBook.IsDiscoverable"/>
        bool IsDiscoverable(int spell);

        /// <inheritdoc cref="SpellBook.IndexOf"/>
        int IndexOf(string id);

        /// <inheritdoc cref="SpellBook.IsInfinite"/>
        bool IsInfinite(TribeId tribe);

        /// <inheritdoc cref="SpellBook.ChargingOnlySpell"/>
        int ChargingOnlySpell(TribeId tribe);
    }
}
