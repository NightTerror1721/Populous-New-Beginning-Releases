using Populous.Core.Spatial;
using Populous.Simulation.Effects;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Pieces.Hazards
{
    /// <summary>
    /// <c>spawn-swarm</c> (the insect plague's flies): the effect's swarm of <c>flies</c> flies (<see cref="InsectSwarms"/>,
    /// released with the effect), made once: each within ±<c>spread</c> of the effect, a hover offset −<c>hover</c> …
    /// <c>hover</c> − 1 over the ground, a velocity 0 … <c>flyVelocity</c> − 1, five more dots within ±<c>spread</c>; it starts
    /// <c>startHeight</c> over the ground (1.5 case 0x1b, overwrites the altitude the spawn passes); in its owner's colour 1 in
    /// <c>ownerColourOneIn</c> (rand &amp; 3; the original 1 in 16).
    /// </summary>
    internal sealed class SpawnSwarmPiece : IActionPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("spawn-swarm", PieceFamily.Action, "Makes the effect's swarm of flies.", 0,
            PieceParam.Int("flies", 60, 0, 255), PieceParam.Int("spread", 0x100, 0, 65536), PieceParam.Int("hover", 0x40, 0, 4096),
            PieceParam.Int("flyVelocity", 0x80, 1, 4096), PieceParam.Int("ownerColourOneIn", 4, 1, 1024), PieceParam.Int("startHeight", 0x32, 0, 8192));

        /// <summary>Makes the flies, once.</summary>
        public StepOutcome Run(ref PieceContext c)
        {
            World world = c.Services.World;
            if (!world.Entities.Effects.IsAlive(c.Effect))
            {
                return StepOutcome.Continue;
            }

            InsectSwarm swarm = world.Swarms.Ensure(c.Effect, c.Arg(0));
            if (swarm.Spawned)
            {
                return StepOutcome.Continue;
            }

            WorldCoord at = world.Entities.Effects.Get(c.Effect).Transform.Position;
            var ground = new TerrainSampler(world.Map);
            int spread = c.Arg(1);
            for (int f = 0; f < swarm.Count; f++)
            {
                WorldCoord fly = world.Map.Metrics.Wrap(WorldCoord.FromUnits(at.UnitsX + (c.NextInt(2 * spread) - spread), at.UnitsZ + (c.NextInt(2 * spread) - spread)));
                swarm.X[f] = fly.UnitsX;
                swarm.Z[f] = fly.UnitsZ;
                swarm.Hover[f] = c.NextInt(2 * c.Arg(2)) - c.Arg(2);
                swarm.Y[f] = ground.HeightAt(fly) + c.Arg(5);
                SwarmRolls.Velocity(swarm, f, c.Arg(3), ref c);
                swarm.OwnerColour[f] = c.NextInt(c.Arg(4)) == 0;
                SwarmRolls.Dots(swarm, f, spread, ref c);
            }

            swarm.Spawned = true;
            return StepOutcome.Hit;
        }
    }
}
