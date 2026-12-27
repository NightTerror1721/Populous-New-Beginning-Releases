using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Pieces.Strikes
{
    /// <summary>
    /// <c>launch-projectile</c>: a shot to a random point within <c>spread</c> of the target, spawning <c>impact</c> where it
    /// lands; it starts <c>height</c> above the target, or (<c>straight-down</c>) at <c>height</c> right above the landing
    /// point, as the firestorm's fireballs fall.
    /// </summary>
    internal sealed class LaunchProjectilePiece : IActionPiece
    {
        /// <summary>How far below the ground a straight-down shot aims (in the original: 0x14).</summary>
        internal const int StraightDownSink = 0x14;

        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("launch-projectile", PieceFamily.Action, "Launches a shot that spawns an effect where it lands.", 0,
            PieceParam.Definition("projectile", "projectiles"), PieceParam.Int("height", 1200, 0, 100000), PieceParam.Int("spread", 0, 0, 65536),
            PieceParam.Effect("impact", false), PieceParam.Choice("from", "above-target", "straight-down"));

        /// <inheritdoc />
        public StepOutcome Run(ref PieceContext c)
        {
            World world = c.Services.World;
            WorldCoord to = world.Map.Metrics.Wrap(WorldCoord.FromUnits(c.Target.UnitsX + c.NextRange(-c.Arg(2), c.Arg(2)),
                c.Target.UnitsZ + c.NextRange(-c.Arg(2), c.Arg(2))));
            var ground = new TerrainSampler(world.Map);
            bool down = c.Arg(4) == 1;
            WorldCoord from = down ? to : c.Target;
            int fromAltitude = down ? c.Arg(1) : ground.HeightAt(c.Target) + c.Arg(1);
            // The firestorm aims 0x14 into the ground.
            int toAltitude = ground.HeightAt(to) - (down ? StraightDownSink : 0);
            world.Projectiles.Launch(world, c.Arg(0), -1, c.Owner, from, fromAltitude, to, toAltitude, EntityId.None, c.Target, c.Arg(3));
            return StepOutcome.Hit;
        }
    }
}
