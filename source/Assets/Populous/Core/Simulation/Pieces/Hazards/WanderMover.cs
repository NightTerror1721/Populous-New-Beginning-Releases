using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Pieces.Hazards
{
    /// <summary>
    /// <c>wander</c> (the insect plague): starts on a random heading with a random count of 0 … <c>count</c> − 1; each turn
    /// after the first, within <c>leash</c> of the cast point, the count runs down and when it was 0 it is re-rolled with a new
    /// random heading; farther out, the count is re-rolled and the heading points back to the cast point ± <c>turn</c> / 2;
    /// then <c>speed</c> world units along the heading, <c>height</c> over the ground. It holds while the effect visits a
    /// building (<c>visit-building</c> moves it). State: heading, count, started.
    /// </summary>
    internal sealed class WanderMover : IMoverPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("wander", PieceFamily.Mover, "Wanders around the cast point.", 3,
            PieceParam.Int("speed", 80, 0, 8192), PieceParam.Int("leash", 3072, 0, 65536), PieceParam.Int("height", 200, 0, 8192),
            PieceParam.Int("turn", 128, 0, 2048), PieceParam.Int("count", 32, 1, 1024));

        /// <inheritdoc />
        public void Steer(ref PieceContext c, ref WorldCoord position, ref int altitude, ref Angle heading)
        {
            World world = c.Services.World;
            MapMetrics metrics = world.Map.Metrics;
            int speed = c.Arg(0);
            if (c.TargetEntity.Kind == EntityKind.Building && world.Entities.Buildings.IsAlive(c.TargetEntity))
            {
                return; // visiting: visit-building moves the plague
            }

            if (c.State[2] == 0)
            {
                // heading rand & 0x7ff, count rand & 0x1f; the first turn only moves.
                c.State[2] = 1;
                c.State[0] = c.NextInt(Angle.StepsPerTurn);
                c.State[1] = c.NextInt(c.Arg(4));
            }
            else
            {
                WorldOffset home = metrics.Offset(position, c.Target);
                long x = home.RawX >> WorldCoord.SubUnitBits;
                long z = home.RawZ >> WorldCoord.SubUnitBits;
                if ((x * x) + (z * z) <= (long)c.Arg(1) * c.Arg(1))
                {
                    if (c.State[1]-- == 0)
                    {
                        c.State[1] = c.NextInt(c.Arg(4));
                        c.State[0] = c.NextInt(Angle.StepsPerTurn);
                    }
                }
                else
                {
                    c.State[1] = c.NextInt(c.Arg(4));
                    c.State[0] = (Angle.Atan2(home).Steps + c.NextInt(c.Arg(3)) - (c.Arg(3) / 2)) & Angle.StepMask;
                }
            }

            position = PieceMotion.Step(metrics, position, Angle.FromSteps(c.State[0]), speed);

            heading = Angle.FromSteps(c.State[0]);
            altitude = new TerrainSampler(world.Map).HeightAt(position) + c.Arg(2);
        }
    }
}
