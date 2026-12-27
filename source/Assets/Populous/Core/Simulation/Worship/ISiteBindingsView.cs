using Populous.Core.Identity;
using Populous.Simulation.Triggers;

namespace Populous.Simulation.Worship
{
    /// <summary>The worship sites bound to the triggers, read only (what presentation, UI and the console see of <see cref="SiteBindings"/>).</summary>
    public interface ISiteBindingsView
    {
        /// <inheritdoc cref="SiteBindings.Count"/>
        int Count { get; }

        /// <inheritdoc cref="SiteBindings.SiteOf"/>
        EntityId SiteOf(int trigger);

        /// <inheritdoc cref="SiteBindings.Runtime"/>
        ref readonly SiteRuntime Runtime(int trigger);

        /// <inheritdoc cref="SiteBindings.TriggerOf"/>
        int TriggerOf(EntityId site);

        /// <inheritdoc cref="SiteBindings.Counted"/>
        int Counted(int trigger, TribeId tribe, bool shamansOnly);
    }
}
