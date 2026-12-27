using Populous.Simulation.Effects;

namespace Populous.Simulation.Pieces.Hazards
{
    /// <summary>The random rolls of a swarm's flies, from the effect's stream.</summary>
    internal static class SwarmRolls
    {
        private const int PerFly = InsectSwarms.DotsPerFly;

        /// <summary>Fly <paramref name="f"/>'s five extra dots within ±<paramref name="spread"/> (dot 0, the fly, at 0).</summary>
        internal static void Dots(InsectSwarm swarm, int f, int spread, ref PieceContext c)
        {
            swarm.DotX[f * PerFly] = 0;
            swarm.DotZ[f * PerFly] = 0;
            for (int d = 1; d < PerFly; d++)
            {
                swarm.DotX[(f * PerFly) + d] = c.NextInt(2 * spread) - spread;
                swarm.DotZ[(f * PerFly) + d] = c.NextInt(2 * spread) - spread;
            }
        }

        /// <summary>Fly <paramref name="f"/>'s velocity, 0 … <paramref name="velocity"/> − 1 a axis (the vertical one rolled too, unused).</summary>
        internal static void Velocity(InsectSwarm swarm, int f, int velocity, ref PieceContext c)
        {
            swarm.Vx[f] = c.NextInt(velocity);
            c.NextInt(velocity); // the vertical velocity the original also rolls
            swarm.Vz[f] = c.NextInt(velocity);
        }
    }
}
