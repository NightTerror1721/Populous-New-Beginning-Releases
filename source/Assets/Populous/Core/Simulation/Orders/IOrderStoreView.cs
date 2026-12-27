
namespace Populous.Simulation.Orders
{
    /// <summary>The shared order records, read only (what presentation, UI and the console see of <see cref="OrderStore"/>).</summary>
    public interface IOrderStoreView
    {
        /// <inheritdoc cref="OrderStore.LiveCount"/>
        int LiveCount { get; }

        /// <inheritdoc cref="OrderStore.Capacity"/>
        int Capacity { get; }

        /// <inheritdoc cref="OrderStore.HighWater"/>
        int HighWater { get; }

        /// <inheritdoc cref="OrderStore.HandleAt"/>
        OrderHandle HandleAt(int slot);

        /// <inheritdoc cref="OrderStore.IsLive"/>
        bool IsLive(OrderHandle handle);

        /// <inheritdoc cref="OrderStore.Get"/>
        ref readonly OrderRecord Get(OrderHandle handle);
    }
}
