namespace Populous.Simulation.Loop
{
    /// <summary>One responsibility of the simulation, run once per tick in the order of the <see cref="SimSystemList"/> (ARCHITECTURE §3.4).</summary>
    public interface ISimSystem
    {
        /// <summary>Stable name ("terrain.refresh"): used as an ordering anchor, in stats and in logs.</summary>
        string Name { get; }

        /// <summary>Does this system's work for the tick <see cref="SimContext.Tick"/>. Must not allocate.</summary>
        void Tick(SimContext context);
    }
}
