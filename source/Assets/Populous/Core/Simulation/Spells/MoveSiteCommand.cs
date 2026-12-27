using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Commands;
using Populous.Simulation.Commands.Selection;
using Populous.Simulation.Tribes;

namespace Populous.Simulation.Spells
{
    /// <summary>
    /// The tribe moves its reincarnation site to a cell. Allowed while the tribe has a living shaman and a site and the rules
    /// let players move sites: the shaman walks there, the move wave levels it, the site swaps and she shoots the new pillars
    /// up (<c>MoveSiteActivity</c>). Scripts and the console can move a site at once with <c>ReincarnationSites.Relocate</c>.
    /// </summary>
    public struct MoveSiteCommand : ICommand
    {
        /// <summary>The new centre cell.</summary>
        public CellCoord Cell;

        /// <summary>A command.</summary>
        public MoveSiteCommand(CellCoord cell)
        {
            Cell = cell;
        }

        /// <inheritdoc />
        public void Write(ref CommandPayload payload, ref CommandBlobWriter blob)
        {
            payload.A = Cell.X;
            payload.B = Cell.Z;
        }

        /// <inheritdoc />
        public void Read(in CommandPayload payload, ReadOnlySpan<byte> blob) =>
            Cell = new CellCoord((int)Math.Max(0, Math.Min(4095, payload.A)), (int)Math.Max(0, Math.Min(4095, payload.B)));
    }
}
