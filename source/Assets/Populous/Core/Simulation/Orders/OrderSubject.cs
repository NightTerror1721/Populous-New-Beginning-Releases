namespace Populous.Simulation.Orders
{
    /// <summary>Who an order is for (plan F6, D9).</summary>
    public enum OrderSubject : byte
    {
        /// <summary>The acting tribe's selected units (the player).</summary>
        Selection = 0,

        /// <summary>The unit ids listed in the command's blob (scripts, AI): the selection is not touched.</summary>
        Listed = 1,
    }
}
