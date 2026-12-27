using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Effects;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Loop;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Spells
{
    /// <summary>The shamans' death and rebirth, read only (what presentation, UI and the console see of <see cref="ShamanLife"/>).</summary>
    public interface IShamanLifeView
    {
        /// <inheritdoc cref="ShamanLife.TryLastCastCell"/>
        bool TryLastCastCell(TribeId tribe, out CellCoord cell);

        /// <inheritdoc cref="ShamanLife.Countdown"/>
        int Countdown(TribeId tribe);

        /// <inheritdoc cref="ShamanLife.Deaths"/>
        int Deaths(TribeId tribe);

        /// <inheritdoc cref="ShamanLife.LivesLeft"/>
        int LivesLeft(TribeId tribe);

        /// <inheritdoc cref="ShamanLife.ShamanOf"/>
        EntityId ShamanOf(TribeId tribe);
    }
}
