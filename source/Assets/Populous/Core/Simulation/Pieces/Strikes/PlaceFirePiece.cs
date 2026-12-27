using Populous.Core.Spatial;
using Populous.Simulation.Fire;

namespace Populous.Simulation.Pieces.Strikes
{
    /// <summary>
    /// <c>place-fire</c>: a fire scenery (type 5 model 10, <c>scenery</c> "fire", the 3-D flame object 5) at the target on
    /// land, burning <c>turns</c> turns at <c>size</c>, shrinking to nothing, then gone (lightning 24, firestorm 22; unless
    /// <c>smoke</c>). Its light is the effect's cue.
    /// </summary>
    internal sealed class PlaceFirePiece : IActionPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("place-fire", PieceFamily.Action, "Places a burning fire on the ground at the target.", 0,
            PieceParam.Definition("scenery", "scenery"), PieceParam.Int("turns", 24, 1, 100000), PieceParam.Bool("smoke", false),
            PieceParam.Int("size", Ignition.DefaultFireSize, 1, 0x1000));

        /// <inheritdoc />
        public StepOutcome Run(ref PieceContext c) =>
            Light(c.Services.World, c.Target, c.Arg(0), c.Arg(1), c.Arg(2) != 0, c.Arg(3)) ? StepOutcome.Hit : StepOutcome.Continue;

        /// <summary>A fire scenery of definition <paramref name="scenery"/> at <paramref name="target"/> (land only), lit for <paramref name="turns"/>.</summary>
        internal static bool Light(World world, WorldCoord target, int scenery, int turns, bool smoke, int size) =>
            world.Ignition.LightFire(target, scenery, turns, size, smoke, smoke, out _);
    }
}
