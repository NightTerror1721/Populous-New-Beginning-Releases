using System;
using Populous.Core.Identity;
using Populous.Simulation;
using Populous.Simulation.Spells;
using Populous.Simulation.Tribes;

namespace Populous.UI.Hud
{
    /// <summary>
    /// What the HUD reads of a running match (plan F13 D2–D3): read-only, plus a version number per kind of data so a
    /// presenter rebuilds only when its data changed. Presenters never write the world: presses become commands
    /// (<see cref="HudContext.Commands"/>).
    /// </summary>
    public interface IHudWorld
    {
        /// <summary>True while a match is bound; the other members are only valid then.</summary>
        bool HasMatch { get; }

        /// <summary>The simulation tick last observed.</summary>
        long Tick { get; }

        /// <summary>The tribe the player controls.</summary>
        TribeId LocalTribe { get; }

        /// <summary>The version of <paramref name="kind"/>: larger after each change of that data (0 before the first look).</summary>
        long Version(HudDataKind kind);

        /// <summary>The terrain regions changed since the bind (for the scanner's ground, F13.5).</summary>
        HudTerrainChanges TerrainChanges { get; }

        /// <summary>The whole read-only world, for queries no narrower member covers.</summary>
        IWorldView View { get; }

        /// <summary>The economy of <paramref name="tribe"/> (mana, people, housing…).</summary>
        ref readonly TribeEconomyState Economy(TribeId tribe);

        /// <summary>The spell book (states per tribe and spell).</summary>
        ISpellBookView Spells { get; }

        /// <summary>The tribes the level has (in play when it started or since), by id; the local one included.</summary>
        ReadOnlySpan<TribeId> TribesInLevel { get; }

        /// <summary>Follower counts of this tick, whole world or the local area (<see cref="LocalArea"/>); null without a match.</summary>
        Populous.Simulation.Tribes.FollowerCensus Census { get; }

        /// <summary>The local counts' area (the original's local mode), null = whole world.</summary>
        Populous.Simulation.Tribes.IFollowerArea LocalArea { get; set; }
    }
}
