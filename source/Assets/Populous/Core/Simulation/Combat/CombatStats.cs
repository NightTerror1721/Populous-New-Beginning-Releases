using System;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;

namespace Populous.Simulation.Combat
{
    /// <summary>
    /// Per-tribe fight statistics: fights ended, kills, the kill score (the victims' kill credit) and whether the tribe had its
    /// first-fight alert. Hashed. End-of-game screens read it (F13).
    /// </summary>
    public sealed class CombatStats : IStateHashable
    {
        private const int Tribes = TribeId.MaxTribes + 1;
        private readonly int[] _fightsEnded = new int[Tribes];
        private readonly int[] _kills = new int[Tribes];
        private readonly int[] _killScore = new int[Tribes];
        private readonly bool[] _alerted = new bool[Tribes];
        private readonly int[] _converted = new int[Tribes];
        private readonly int[] _lost = new int[Tribes];

        /// <summary>Fights that ended with <paramref name="tribe"/> standing (or in them).</summary>
        public int FightsEnded(TribeId tribe) => _fightsEnded[tribe.Raw];

        /// <summary>People <paramref name="tribe"/> killed in fights.</summary>
        public int Kills(TribeId tribe) => _kills[tribe.Raw];

        /// <summary>The kill credit of those people summed.</summary>
        public int KillScore(TribeId tribe) => _killScore[tribe.Raw];

        /// <summary>People <paramref name="tribe"/>'s preachers converted (plan F11.9).</summary>
        public int Converted(TribeId tribe) => _converted[tribe.Raw];

        /// <summary>People <paramref name="tribe"/> lost to enemy preachers.</summary>
        public int LostToPreachers(TribeId tribe) => _lost[tribe.Raw];

        internal void Converted(TribeId by, TribeId from)
        {
            _converted[by.Raw]++;
            _lost[from.Raw]++;
        }

        internal void FightEnded(TribeId tribe) => _fightsEnded[tribe.Raw]++;

        internal void Killed(TribeId killer, int credit)
        {
            _kills[killer.Raw]++;
            _killScore[killer.Raw] += Math.Max(0, credit);
        }

        // True the first time (the tribe's first fight engaged).
        internal bool FirstAlert(TribeId tribe)
        {
            if (_alerted[tribe.Raw])
            {
                return false;
            }

            _alerted[tribe.Raw] = true;
            return true;
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            for (int i = 0; i < Tribes; i++)
            {
                hasher.Add(_fightsEnded[i]);
                hasher.Add(_kills[i]);
                hasher.Add(_killScore[i]);
                hasher.Add(_alerted[i]);
                if (_converted[i] != 0 || _lost[i] != 0)
                {
                    hasher.Add(_converted[i]);
                    hasher.Add(_lost[i]);
                }
            }
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.AddArray(_fightsEnded);
            writer.AddArray(_kills);
            writer.AddArray(_killScore);
            writer.AddArray(_alerted);
            writer.AddArray(_converted);
            writer.AddArray(_lost);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            reader.ReadArray(_fightsEnded.AsSpan());
            reader.ReadArray(_kills.AsSpan());
            reader.ReadArray(_killScore.AsSpan());
            reader.ReadArray(_alerted.AsSpan());
            reader.ReadArray(_converted.AsSpan());
            reader.ReadArray(_lost.AsSpan());
        }
    }
}
