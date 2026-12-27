using Populous.Simulation.Entities;

namespace Populous.Simulation.Resources
{
    /// <summary>The trees waiting to grow back, read only (what presentation, UI and the console see of <see cref="TreeRegrowths"/>).</summary>
    public interface ITreeRegrowthsView
    {
        /// <inheritdoc cref="TreeRegrowths.Count"/>
        int Count { get; }

        /// <inheritdoc cref="TreeRegrowths.DefinitionAt"/>
        DefinitionIndex DefinitionAt(int index);

        /// <inheritdoc cref="TreeRegrowths.CellAt"/>
        int CellAt(int index);

        /// <inheritdoc cref="TreeRegrowths.TurnsLeftAt"/>
        int TurnsLeftAt(int index);
    }
}
