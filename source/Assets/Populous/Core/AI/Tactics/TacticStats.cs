using System;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;

namespace Populous.AI.Tactics
{
    /// <summary>
    /// Results per tactic and enemy tribe (design module <c>tactics</c>, TacticStats) and the adaptation factor they move
    /// (design module <c>adaptation</c>): 100 at the start, ±step a success or a failure, kept within
    /// <see cref="MinFactor"/>-<see cref="MaxFactor"/>. Learns within a match only; hashed.
    /// </summary>
    public sealed class TacticStats : IStateHashable
    {
        /// <summary>Lowest factor (percent).</summary>
        public const int MinFactor = 50;

        /// <summary>Highest factor (percent).</summary>
        public const int MaxFactor = 150;

        /// <summary>Factor step of one result at adaptability 50 and <c>adaptRate</c> 100.</summary>
        public const int BaseStep = 10;

        private const int Tribes = TribeId.MaxTribes + 1;

        private readonly int[] _tries;
        private readonly int[] _successes;
        private readonly int[] _factors;

        /// <summary>Creates empty statistics.</summary>
        public TacticStats()
        {
            int size = TacticLibrary.Count * Tribes;
            _tries = new int[size];
            _successes = new int[size];
            _factors = new int[size];
            for (int i = 0; i < size; i++)
            {
                _factors[i] = 100;
            }
        }

        /// <summary>Runs of <paramref name="tactic"/> against <paramref name="enemy"/> that launched something.</summary>
        public int Tries(TacticId tactic, TribeId enemy) => _tries[Index(tactic, enemy)];

        /// <summary>Of those, the ones that succeeded.</summary>
        public int Successes(TacticId tactic, TribeId enemy) => _successes[Index(tactic, enemy)];

        /// <summary>Adaptation factor in percent (100 = the character's weight unchanged).</summary>
        public int Factor(TacticId tactic, TribeId enemy) => _factors[Index(tactic, enemy)];

        /// <summary>
        /// The step one result moves the factor: <see cref="BaseStep"/> x adaptability / 50 x <paramref name="adaptRate"/> / 100.
        /// </summary>
        public static int Step(int adaptability, int adaptRate) => BaseStep * adaptability * adaptRate / 5000;

        /// <summary>Records a result and moves the factor by <paramref name="step"/> (up on success, down on failure).</summary>
        public void Record(TacticId tactic, TribeId enemy, bool success, int step)
        {
            int i = Index(tactic, enemy);
            _tries[i]++;
            int factor = _factors[i] - step;
            if (success)
            {
                _successes[i]++;
                factor = _factors[i] + step;
            }

            _factors[i] = System.Math.Max(MinFactor, System.Math.Min(MaxFactor, factor));
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            for (int i = 0; i < _tries.Length; i++)
            {
                if (_tries[i] != 0)
                {
                    hasher.Add(i);
                    hasher.Add(_tries[i]);
                    hasher.Add(_successes[i]);
                    hasher.Add(_factors[i]);
                }
            }
        }

        private static int Index(TacticId tactic, TribeId enemy) => ((int)tactic * Tribes) + enemy.Raw;

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.AddArray(_tries);
            writer.AddArray(_successes);
            writer.AddArray(_factors);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            reader.ReadArray(_tries.AsSpan());
            reader.ReadArray(_successes.AsSpan());
            reader.ReadArray(_factors.AsSpan());
        }
    }
}
