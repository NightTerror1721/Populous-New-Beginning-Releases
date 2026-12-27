using System;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;

namespace Populous.AI.Strategy
{
    /// <summary>
    /// What the AIs of a match tell each other (design: partner and <c>waveSync</c>): each tribe's target tribe and its last
    /// wave. Written by the strategist and Military of each tribe, read by its allies and by the tribes that serve it.
    /// </summary>
    public sealed class AllyBoard : IStateHashable
    {
        private readonly TribeId[] _targets = new TribeId[TribeId.MaxTribes + 1];
        private readonly TribeId[] _waveTargets = new TribeId[TribeId.MaxTribes + 1];
        private readonly long[] _waveTicks = new long[TribeId.MaxTribes + 1];
        private readonly bool[] _waveAnswers = new bool[TribeId.MaxTribes + 1];
        private readonly TribeId[] _attackers = new TribeId[TribeId.MaxTribes + 1];

        /// <summary>A board with no target and no wave.</summary>
        public AllyBoard()
        {
            for (int i = 0; i < _waveTicks.Length; i++)
            {
                _waveTicks[i] = -1;
            }
        }

        /// <summary>The target tribe <paramref name="tribe"/>'s AI chose (neutral = none or no AI).</summary>
        public TribeId TargetOf(TribeId tribe) => _targets[tribe.Raw];

        /// <summary>Tick of <paramref name="tribe"/>'s last wave (−1 = none).</summary>
        public long WaveTick(TribeId tribe) => _waveTicks[tribe.Raw];

        /// <summary>The tribe <paramref name="tribe"/>'s last wave went to.</summary>
        public TribeId WaveTarget(TribeId tribe) => _waveTargets[tribe.Raw];

        /// <summary>True if <paramref name="tribe"/>'s last wave answered an ally's wave (answers are not answered again).</summary>
        public bool WaveAnswered(TribeId tribe) => _waveAnswers[tribe.Raw];

        /// <summary>The tribe attacking <paramref name="tribe"/>'s base now, as its AI sees it (neutral = none).</summary>
        public TribeId AttackerOf(TribeId tribe) => _attackers[tribe.Raw];

        /// <summary>Records who attacks <paramref name="tribe"/> (neutral = nobody).</summary>
        public void SetAttacker(TribeId tribe, TribeId attacker) => _attackers[tribe.Raw] = attacker;

        /// <summary>Records <paramref name="tribe"/>'s target.</summary>
        public void SetTarget(TribeId tribe, TribeId target) => _targets[tribe.Raw] = target;

        /// <summary>Records a wave of <paramref name="tribe"/> to <paramref name="target"/>.</summary>
        public void WaveLaunched(TribeId tribe, TribeId target, long tick, bool answer)
        {
            _waveTargets[tribe.Raw] = target;
            _waveTicks[tribe.Raw] = tick;
            _waveAnswers[tribe.Raw] = answer;
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            for (int i = 0; i < _targets.Length; i++)
            {
                hasher.Add((uint)_targets[i].Raw);
                hasher.Add((uint)_waveTargets[i].Raw);
                hasher.Add(_waveTicks[i]);
                hasher.Add(_waveAnswers[i]);
                hasher.Add((uint)_attackers[i].Raw);
            }
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.AddArray(_targets);
            writer.AddArray(_waveTargets);
            writer.AddArray(_waveTicks);
            writer.AddArray(_waveAnswers);
            writer.AddArray(_attackers);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            reader.ReadArray(_targets.AsSpan());
            reader.ReadArray(_waveTargets.AsSpan());
            reader.ReadArray(_waveTicks.AsSpan());
            reader.ReadArray(_waveAnswers.AsSpan());
            reader.ReadArray(_attackers.AsSpan());
        }
    }
}
