using System;
using Populous.App.Matches;
using Populous.Core.Serialization;
using Populous.Simulation.Session;

namespace Populous.App.Saving
{
    /// <summary>
    /// The session part of a save (plan F17.3 §3.4 J): the game speed. A loaded match always goes on running (replaces Q6 a),
    /// so whether it was paused is kept only for the record.
    /// </summary>
    public sealed class SessionSavePart : IMatchSavePart
    {
        /// <summary>Part id in the save.</summary>
        public const string Id = "session";

        private const ushort Version = 1;

        private readonly Func<MatchSession> _session;

        /// <summary>A part for the session <paramref name="session"/> returns (the current one).</summary>
        public SessionSavePart(Func<MatchSession> session)
        {
            _session = session ?? throw new ArgumentNullException(nameof(session));
        }

        /// <inheritdoc/>
        public string PartId => Id;

        /// <summary>Whether the match was paused when saved (after <see cref="Load"/>).</summary>
        public bool WasPaused { get; private set; }

        /// <inheritdoc/>
        public byte[] Save()
        {
            MatchSession session = _session();
            var writer = new StateWriter(32);
            writer.BeginBlock(Id, Version);
            writer.Add(session != null ? session.Speed.Multiplier : GameSpeed.Normal);
            writer.Add(session != null && session.IsPaused);
            writer.EndBlock();
            return writer.ToArray();
        }

        /// <inheritdoc/>
        public void Load(ReadOnlySpan<byte> data)
        {
            var reader = new StateReader(data.ToArray());
            reader.EnterBlock(Id, Version);
            int multiplier = reader.ReadInt();
            bool paused = reader.ReadBool();
            reader.LeaveBlock();
            if (multiplier < 1 || multiplier > GameSpeed.MaxDebug)
            {
                throw new StateFormatException("session: speed ×" + multiplier);
            }

            MatchSession session = _session();
            if (session != null)
            {
                session.SetSpeed(new GameSpeed(multiplier));
                session.SetPaused(false);
                session.ResetClock(); // the time spent loading is not caught up
            }

            WasPaused = paused;
        }
    }
}
