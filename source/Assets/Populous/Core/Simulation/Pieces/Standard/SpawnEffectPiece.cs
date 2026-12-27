using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Effects;
using Populous.Simulation.Entities;
using Populous.Simulation.Units;

namespace Populous.Simulation.Pieces.Standard
{
    /// <summary>
    /// <c>spawn-effect</c>: spawns another effect (count of them, spread at random: ±<c>spread</c> on each axis, or with
    /// <c>polarRange</c> &gt; 0 at a distance (rand % <c>polarRange</c>) · <c>polarStep</c>, drawn first, and a random angle
    /// (rand &amp; 0x7ff), as the volcano's lava gloops), same owner and origin; with <c>ground</c>, only when the point is
    /// land or water (the fireball's fire or splash).
    /// </summary>
    internal sealed class SpawnEffectPiece : IActionPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("spawn-effect", PieceFamily.Action, "Spawns effects around a point.", 0,
            PieceParam.Effect("effect"), PieceParam.Choice("at", "target", "self", "origin", "target-cell"), PieceParam.Int("count", 1, 1, 256),
            PieceParam.Int("spread", 0, 0, 65536), PieceParam.Choice("tribe", StandardPieces.Tribes),
            PieceParam.Choice("ground", "any", "land", "water"), PieceParam.Int("polarRange", 0, 0, 65536), PieceParam.Int("polarStep", 1, 1, 256),
            PieceParam.Int("ring", 0, 0, 65536));

        /// <inheritdoc />
        public StepOutcome Run(ref PieceContext c)
        {
            int choice = c.Arg(1);
            MapMetrics metrics = c.Services.World.Map.Metrics;
            WorldCoord at = choice == 1 ? c.Position : choice == 2 ? c.Origin : choice == 3 ? metrics.CellCenter(metrics.CellOf(c.Target)) : c.Target;
            int ground = c.Arg(5);
            if (ground != 0 && Terrain.ShoreLand.IsLandAt(c.Services.World.Map, at) != (ground == 1))
            {
                return StepOutcome.Continue;
            }

            TribeId tribe = StandardPieces.Tribe(ref c, c.Arg(4));
            int spawned = 0;
            for (int i = 0; i < c.Arg(2); i++)
            {
                WorldCoord point = at;
                int spread = c.Arg(3);
                if (c.Arg(8) > 0)
                {
                    // On a circle: a random direction at that distance.
                    point = PieceMotion.Step(metrics, at, Angle.FromSteps(c.NextInt(Angle.StepsPerTurn)), c.Arg(8));
                }
                else if (c.Arg(6) > 0)
                {
                    int distance = c.NextInt(c.Arg(6)) * c.Arg(7);
                    point = PieceMotion.Step(metrics, at, Angle.FromSteps(c.NextInt(Angle.StepsPerTurn)), distance);
                }
                else if (spread > 0)
                {
                    point = WorldCoord.FromRaw(at.RawX + (c.NextRange(-spread, spread) << WorldCoord.SubUnitBits),
                        at.RawZ + (c.NextRange(-spread, spread) << WorldCoord.SubUnitBits));
                }

                var spawn = new EffectSpawn { Owner = tribe, Target = point, Origin = c.Origin, TargetEntity = c.TargetEntity, Source = c.Effect, Beneficiary = c.Beneficiary };
                if (!c.Services.Spawner.Spawn(c.Arg(0), in spawn).IsNone)
                {
                    spawned++;
                }
            }

            return spawned > 0 ? StepOutcome.Hit : StepOutcome.Continue;
        }
    }
}
