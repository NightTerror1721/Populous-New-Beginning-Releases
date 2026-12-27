using Populous.Core.Spatial;

namespace Populous.UI.Hud.Ports
{
    /// <summary>
    /// The camera moves the HUD asks for (scanner click, zoom to a follower or a message's place): local, never a command.
    /// The composition root implements it over the planet camera.
    /// </summary>
    public interface ICameraPort
    {
        /// <summary>Centres the view on <paramref name="cell"/> at once, keeping the angle.</summary>
        void JumpTo(CellCoord cell);

        /// <summary>The cell at the centre of the view (the scanner's centre).</summary>
        CellCoord Centre { get; }

        /// <summary>The view's turn, 0 … 2047 (2048 steps a turn; the scanner turns with it).</summary>
        int Angle { get; }
    }
}
