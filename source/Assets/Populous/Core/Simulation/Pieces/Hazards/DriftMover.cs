using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Pieces.Hazards
{
    /// <summary>
    /// <c>drift</c> (the whirlwind): it starts on a random heading with a timer of rand(<c>backReroll</c>); each turn the timer
    /// runs down and, below 1, is rolled again (rand(<c>backReroll</c>) for the first <c>biasBackTurns</c>, then
    /// rand(<c>awayReroll</c>): 0 and 1 both mean one turn) with a heading towards the cast point ± <c>backSpread</c> steps,
    /// then away from the caster's side (± <c>awaySpread</c>); then <c>speed</c> world units along the heading, on the ground.
    /// State: heading, timer, started.
    /// </summary>
    internal sealed class DriftMover : IMoverPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("drift", PieceFamily.Mover, "Drifts back to the cast point, then away from the caster.", 3,
            PieceParam.Int("speed", 120, 0, 8192), PieceParam.Int("biasBackTurns", 100, 0, 100000), PieceParam.Int("backSpread", 0xe3, 0, 1024),
            PieceParam.Int("awaySpread", 0x1aa, 0, 1024), PieceParam.Int("backReroll", 8, 1, 1024), PieceParam.Int("awayReroll", 32, 1, 1024));

        /// <inheritdoc />
        public void Steer(ref PieceContext c, ref WorldCoord position, ref int altitude, ref Angle heading)
        {
            MapMetrics metrics = c.Services.World.Map.Metrics;
            if (c.State[2] == 0)
            {
                // heading rand & 0x7ff, timer rand & 7.
                c.State[2] = 1;
                c.State[0] = c.NextInt(Angle.StepsPerTurn);
                c.State[1] = c.NextInt(c.Arg(4));
            }

            if (--c.State[1] < 1)
            {
                bool back = c.Age < c.Arg(1);
                WorldOffset towards = back ? metrics.Offset(position, c.Target) : metrics.Offset(c.Origin, position);
                Angle aim = (towards.RawX | towards.RawZ) == 0 ? Angle.FromSteps(c.State[0]) : Angle.Atan2(towards);
                int spread = back ? c.Arg(2) : c.Arg(3);
                c.State[0] = (aim + c.NextRange(-spread, spread)).Steps;
                c.State[1] = c.NextInt(back ? c.Arg(4) : c.Arg(5));
            }

            heading = Angle.FromSteps(c.State[0]);
            position = PieceMotion.Step(metrics, position, heading, c.Arg(0));
            altitude = new TerrainSampler(c.Services.World.Map).HeightAt(position);
        }
    }
}
