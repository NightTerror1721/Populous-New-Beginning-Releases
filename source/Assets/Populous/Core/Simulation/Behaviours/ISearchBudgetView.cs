namespace Populous.Simulation.Behaviours
{
    /// <summary>The per-tick search budget and its totals, read only (what presentation, UI and the console see of <see cref="SearchBudget"/>).</summary>
    public interface ISearchBudgetView
    {
        /// <inheritdoc cref="SearchBudget.Taken"/>
        int Taken { get; }

        /// <inheritdoc cref="SearchBudget.Refused"/>
        int Refused { get; }

        /// <inheritdoc cref="SearchBudget.PerTick"/>
        int PerTick { get; }

        /// <inheritdoc cref="SearchBudget.TotalTaken"/>
        long TotalTaken { get; }

        /// <inheritdoc cref="SearchBudget.TotalRefused"/>
        long TotalRefused { get; }
    }
}
