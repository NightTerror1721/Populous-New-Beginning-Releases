namespace Populous.Simulation.Movement
{
    /// <summary>How a planned turn step ends (<see cref="StepPlan"/>).</summary>
    internal enum StepEnd : byte
    {
        /// <summary>It walks on.</summary>
        WalksOn = 0,

        /// <summary>It arrives.</summary>
        Arrives = 1,

        /// <summary>It gives up (stuck with no repaths left).</summary>
        Fails = 2,
    }
}
