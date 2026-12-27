using Populous.Core.Identity;

namespace Populous.Simulation.Effects
{
    /// <summary>The insect plagues' flies, read only (what presentation sees of <see cref="InsectSwarms"/>).</summary>
    public interface ISwarmsView
    {
        /// <summary>Swarms alive.</summary>
        int Count { get; }

        /// <summary>The swarm of <paramref name="effect"/> (read only from outside the simulation), or null.</summary>
        InsectSwarm Of(EntityId effect);
    }
}
