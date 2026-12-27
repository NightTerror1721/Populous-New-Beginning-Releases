using Populous.Core.Identity;

namespace Populous.Simulation.Tribes
{
    /// <summary>Who is allied with whom, read only (what presentation, UI and the console see of <see cref="TribeRelations"/>).</summary>
    public interface ITribeRelationsView
    {
        /// <inheritdoc cref="TribeRelations.IsAllied"/>
        bool IsAllied(TribeId a, TribeId b);

        /// <inheritdoc cref="TribeRelations.AreEnemies"/>
        bool AreEnemies(TribeId a, TribeId b);
    }
}
