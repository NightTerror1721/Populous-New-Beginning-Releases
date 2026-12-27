namespace Populous.Simulation.Buildings
{
    /// <summary>The wrecks of sunk buildings, read only (what presentation sees of <see cref="SinkingWrecks"/>).</summary>
    public interface ISinkingWrecksView
    {
        /// <summary>Wrecks going down.</summary>
        int Count { get; }

        /// <summary>Wreck <paramref name="index"/> (0 … <see cref="Count"/> − 1).</summary>
        ref readonly SinkingWreck this[int index] { get; }
    }
}
