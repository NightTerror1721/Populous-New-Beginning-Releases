using Populous.Core.Identity;

namespace Populous.DevConsole
{
    /// <summary>
    /// The tribe the console acts for: the local seat, or the tribe being watched. One instance is shared by every console
    /// class of a match and moved by the viewer when the seat moves (F12, the spectator's tribe bar), so no command keeps
    /// acting for the tribe the match started with.
    /// </summary>
    public sealed class ConsoleTribe
    {
        private TribeId _tribe;

        /// <summary>Acting for <paramref name="tribe"/> (Neutral: tribe 1).</summary>
        public ConsoleTribe(TribeId tribe)
        {
            Tribe = tribe;
        }

        /// <summary>The tribe (never Neutral: tribe 1 then).</summary>
        public TribeId Tribe
        {
            get => _tribe;
            set => _tribe = value.IsNeutral ? TribeId.FromRaw(1) : value;
        }
    }
}
