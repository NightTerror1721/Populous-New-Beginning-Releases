using System;
using Populous.Core.Spatial;
using Populous.Simulation.Effects;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Pieces.Hazards
{
    /// <summary>
    /// <c>move-swarm</c> (the insect plague's flies): one turn of the effect's swarm (<see cref="InsectSwarms"/>, made by
    /// <c>spawn-swarm</c>). Over the last <c>fadeTurns</c> turns of <c>life</c> the flies whose number &amp; 15 equals the
    /// turns left go. Then each fly by its state: hovering, towards the effect at ±<c>hoverPull</c>; going in (set by
    /// <c>visit-building</c>), its dots shrinking, to the door with its velocity reset to half the way, then in to the inside
    /// point, where it is not drawn; leaving, back out to the door, drawn again, then hovering. A seek ends within <c>reach</c>
    /// (|dx| + |dz|), else steps at ±<c>seekPull</c>; every step sinks <c>sink</c> a turn towards the ground + its hover
    /// offset. Flies a carrier holds (<see cref="InsectSwarm.IsCarried"/>) are left to it.
    /// </summary>
    internal sealed class MoveSwarmPiece : IActionPiece
    {
        private const int Dots = InsectSwarms.DotsPerFly;

        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("move-swarm", PieceFamily.Action, "Moves the effect's swarm of flies.", 0,
            PieceParam.Int("life", 200, 0, int.MaxValue), PieceParam.Int("fadeTurns", 15, 0, 15), PieceParam.Int("hoverPull", 0x80, 0, 4096),
            PieceParam.Int("seekPull", 0x40, 0, 4096), PieceParam.Int("reach", 200, 0, 65536), PieceParam.Int("sink", 0x23, 0, 4096));

        /// <summary>The fade, then every fly moved.</summary>
        public StepOutcome Run(ref PieceContext c)
        {
            World world = c.Services.World;
            InsectSwarm swarm = world.Entities.Effects.IsAlive(c.Effect) ? world.Swarms.Of(c.Effect) : null;
            if (swarm == null)
            {
                return StepOutcome.Continue;
            }

            Fade(swarm, ref c);
            var ground = new TerrainSampler(world.Map);
            WorldCoord effect = world.Entities.Effects.Get(c.Effect).Transform.Position;
            for (int f = 0; f < swarm.Count; f++)
            {
                if (swarm.IsCarried(f))
                {
                    continue; // on a carrier's spiral (the original's states 4 … 0x16)
                }

                switch (swarm.State[f])
                {
                    case InsectSwarm.Hovering:
                        Fly(swarm, f, effect.UnitsX, effect.UnitsZ, c.Arg(2), c.Arg(5), ground);
                        break;
                    case InsectSwarm.GoingIn:
                        for (int d = 1; d < Dots; d++)
                        {
                            int i = (f * Dots) + d;
                            swarm.DotX[i] = swarm.DotX[i] > 0 ? Math.Max(0, swarm.DotX[i] - 2) : 0;
                            swarm.DotZ[i] = swarm.DotZ[i] > 0 ? Math.Max(0, swarm.DotZ[i] - 2) : 0;
                        }

                        if (Seek(swarm, f, swarm.DoorX, swarm.DoorZ, true, ref c, ground))
                        {
                            swarm.State[f] = InsectSwarm.Entering;
                        }

                        break;
                    case InsectSwarm.Entering:
                        if (Seek(swarm, f, swarm.InsideX, swarm.InsideZ, false, ref c, ground))
                        {
                            swarm.Hidden[f] = true;
                        }

                        break;
                    case InsectSwarm.Leaving:
                        if (Seek(swarm, f, swarm.DoorX, swarm.DoorZ, false, ref c, ground))
                        {
                            swarm.Hidden[f] = false;
                            swarm.State[f] = InsectSwarm.Hovering;
                        }

                        break;
                }
            }

            return StepOutcome.Continue;
        }

        // over the last fadeTurns (15) turns, the flies whose number & 15 equals the turns left go (they stop counting).
        private static void Fade(InsectSwarm swarm, ref PieceContext c)
        {
            int left = c.Arg(0) - c.Age;
            if (left < 1 || left > c.Arg(1))
            {
                return;
            }

            for (int f = 0; f < swarm.Count; f++)
            {
                if ((f & 15) == left)
                {
                    swarm.Hidden[f] = true;
                    swarm.State[f] = InsectSwarm.Gone;
                }
            }
        }

        // True when within reach (200, |dx| + |dz|); else a step towards the point at ±seekPull (64).
        private static bool Seek(InsectSwarm swarm, int f, int x, int z, bool reset, ref PieceContext c, TerrainSampler ground)
        {
            Towards(swarm, f, x, z, ground, out int dx, out int dz);
            if (reset)
            {
                swarm.Vx[f] = dx / 2;
                swarm.Vz[f] = dz / 2;
            }

            if (Math.Abs(dx) + Math.Abs(dz) < c.Arg(4))
            {
                return true;
            }

            Fly(swarm, f, x, z, c.Arg(3), c.Arg(5), ground);
            return false;
        }

        // The way from fly f to (x, z) across the map edge (the original's 16-bit differences wrap the same way).
        private static void Towards(InsectSwarm swarm, int f, int x, int z, TerrainSampler ground, out int dx, out int dz)
        {
            WorldOffset d = ground.Metrics.Offset(WorldCoord.FromUnits(swarm.X[f], swarm.Z[f]), WorldCoord.FromUnits(x, z));
            dx = (int)(d.RawX >> WorldCoord.SubUnitBits);
            dz = (int)(d.RawZ >> WorldCoord.SubUnitBits);
        }

        private static void Fly(InsectSwarm swarm, int f, int x, int z, int limit, int sink, TerrainSampler ground)
        {
            Towards(swarm, f, x, z, ground, out int dx, out int dz);
            int m = Math.Max(1, Math.Abs(dx) + Math.Abs(dz));
            swarm.Vx[f] = Math.Max(-limit, Math.Min(limit, swarm.Vx[f] + ((dx << 5) / m)));
            swarm.Vz[f] = Math.Max(-limit, Math.Min(limit, swarm.Vz[f] + ((dz << 5) / m)));
            WorldCoord moved = ground.Metrics.Wrap(WorldCoord.FromUnits(swarm.X[f] + swarm.Vx[f], swarm.Z[f] + swarm.Vz[f]));
            swarm.X[f] = moved.UnitsX;
            swarm.Z[f] = moved.UnitsZ;
            int floor = ground.HeightAt(moved);
            int hover = swarm.Hover[f] + floor;
            if (hover < swarm.Y[f])
            {
                swarm.Y[f] -= sink;
                if (swarm.Y[f] < hover)
                {
                    swarm.Y[f] = hover;
                }
            }

            if (swarm.Y[f] < floor)
            {
                swarm.Y[f] = floor + 2;
            }
        }
    }
}
