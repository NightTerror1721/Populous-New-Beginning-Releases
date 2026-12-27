using System.Collections.Generic;
using Populous.Data.Skirmish;

namespace Populous.Data.Saving
{
    /// <summary>
    /// The mode part of a skirmish or single-level save (plan F17.3 §3.2): who plays the match. The skirmish setup itself
    /// rides in the setup section (<see cref="SaveDocument.Setup"/>), the built level in the level section.
    /// </summary>
    public sealed class SaveMatchData
    {
        /// <summary>The local player's tribe (raw 1-8), or 0 when only watching.</summary>
        public int LocalTribe { get; set; }

        /// <summary>Every tribe played by the computer and the local player only watches.</summary>
        public bool Spectating { get; set; }

        /// <summary>
        /// The computer seats of a skirmish (character and skill as drawn), or null: then the level's computer tribes play
        /// (all tribes when <see cref="Spectating"/>).
        /// </summary>
        public List<AiSeat> AiSeats { get; set; }
    }
}
