using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Pieces.Strikes
{
    /// <summary>
    /// <c>lob-shots</c> (the volcano's fireballs; the shots 8/7 and 8/8): one start point a run, at a distance (rand %
    /// <c>startRange</c>) · <c>startStep</c> (drawn first) and a random angle from the effect, at the effect's altitude (the
    /// cast's ground, never updated); then a roll rand % <c>roll</c>: below <c>smallBelow</c>, rand % <c>smallCount</c> shots
    /// of <c>small</c> (each landing as <c>smallImpact</c>); else below <c>bigBelow</c>, one shot of <c>big</c> <c>bigLift</c>
    /// higher (landing as <c>bigImpact</c>); else none. Each shot draws its speed <c>speedMin</c> + rand % <c>speedRange</c>,
    /// its heading (rand &amp; 0x7ff) and its climb <c>upMin</c> + rand % <c>upRange</c>, and loses <c>gravity</c> of climb a
    /// turn (<see cref="Projectiles.ProjectileStore.Lob"/>); owned by the effect's owner. Its look and launch sound (0xbc) are
    /// the projectile's flight cue.
    /// </summary>
    internal sealed class LobShotsPiece : IActionPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("lob-shots", PieceFamily.Action, "Lobs shots out of the effect by chance.", 0,
            PieceParam.Definition("small", "projectiles"), PieceParam.Effect("smallImpact", false), PieceParam.Definition("big", "projectiles"),
            PieceParam.Effect("bigImpact", false), PieceParam.Int("roll", 8, 1, 100000), PieceParam.Int("smallBelow", 2, 0, 100000),
            PieceParam.Int("bigBelow", 4, 0, 100000), PieceParam.Int("smallCount", 8, 1, 256), PieceParam.Int("bigLift", 100, -4096, 4096),
            PieceParam.Int("startRange", 128, 1, 65536), PieceParam.Int("startStep", 2, 0, 256), PieceParam.Int("speedMin", 0x60, 0, 8192),
            PieceParam.Int("speedRange", 0x80, 1, 8192), PieceParam.Int("upMin", 0x100, -8192, 8192), PieceParam.Int("upRange", 0x80, 1, 8192),
            PieceParam.Int("gravity", 32, 1, 8192));

        /// <inheritdoc />
        public StepOutcome Run(ref PieceContext c)
        {
            World world = c.Services.World;
            int distance = c.NextInt(c.Arg(9)) * c.Arg(10);
            WorldCoord from = PieceMotion.Step(world.Map.Metrics, c.Position, Angle.FromSteps(c.NextInt(Angle.StepsPerTurn)), distance);
            int altitude = c.Services.AltitudeOf(c.Effect, new TerrainSampler(world.Map).HeightAt(c.Position));
            int roll = c.NextInt(c.Arg(4));
            if (roll < c.Arg(5))
            {
                int shots = c.NextInt(c.Arg(7));
                for (int i = 0; i < shots; i++)
                {
                    Lob(ref c, world, c.Arg(0), c.Arg(1), from, altitude);
                }

                return shots > 0 ? StepOutcome.Hit : StepOutcome.Continue;
            }

            if (roll < c.Arg(6))
            {
                Lob(ref c, world, c.Arg(2), c.Arg(3), from, altitude + c.Arg(8));
                return StepOutcome.Hit;
            }

            return StepOutcome.Continue;
        }

        // A shot's own draws: speed, heading, climb.
        private static void Lob(ref PieceContext c, World world, int projectile, int impact, WorldCoord from, int altitude)
        {
            int speed = c.Arg(11) + c.NextInt(c.Arg(12));
            Angle heading = Angle.FromSteps(c.NextInt(Angle.StepsPerTurn));
            int vx = (int)(((long)heading.Sin().Raw * speed) >> 16);
            int vz = (int)(((long)heading.Cos().Raw * speed) >> 16);
            int up = c.Arg(13) + c.NextInt(c.Arg(14));
            world.Projectiles.Lob(world, projectile, c.Owner, from, altitude, vx, vz, up, c.Arg(15), impact);
        }
    }
}
