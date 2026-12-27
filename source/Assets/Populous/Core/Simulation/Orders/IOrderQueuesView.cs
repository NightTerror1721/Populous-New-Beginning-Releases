using Populous.Core.Mathematics;

namespace Populous.Simulation.Orders
{
    /// <summary>Each unit's order queue, read only (what presentation, UI and the console see of <see cref="OrderQueues"/>).</summary>
    public interface IOrderQueuesView
    {
        /// <inheritdoc cref="OrderQueues.MaxQueued"/>
        int MaxQueued { get; }

        /// <inheritdoc cref="OrderQueues.Count"/>
        int Count(int unitSlot);

        /// <inheritdoc cref="OrderQueues.Current"/>
        OrderHandle Current(int unitSlot);

        /// <inheritdoc cref="OrderQueues.At"/>
        OrderHandle At(int unitSlot, int position);

        /// <inheritdoc cref="OrderQueues.IsRepeating"/>
        bool IsRepeating(int unitSlot);
    }
}
