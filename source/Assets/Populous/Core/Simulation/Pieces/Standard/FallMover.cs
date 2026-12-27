using Populous.Core.Mathematics;
using Populous.Core.Spatial;

namespace Populous.Simulation.Pieces.Standard
{
    /// <summary>
    /// <c>fall</c>: the effect stands where it is at the absolute height <c>from</c> (above sea level, not the land) on its
    /// first turn, then drops <c>speed</c> a turn, through the land if nothing ends it (the meteor; in the original: altitude
    /// −= 0x100 a turn). With <c>on-ground</c> as a phase wait the effect learns when it reached the land. State: started.
    /// </summary>
    internal sealed class FallMover : IMoverPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("fall", PieceFamily.Mover, "Falls from a height above sea level.", 1,
            PieceParam.Int("from", 2048, -32768, 32767), PieceParam.Int("speed", 256, 0, 8192));

        /// <inheritdoc />
        public void Steer(ref PieceContext c, ref WorldCoord position, ref int altitude, ref Angle heading)
        {
            if (c.State[0] == 0)
            {
                c.State[0] = 1;
                altitude = c.Arg(0);
                return;
            }

            altitude -= c.Arg(1);
        }
    }
}
