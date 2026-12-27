using System;
using Populous.Core.Serialization;

namespace Populous.AI.Tactics
{
    /// <summary>
    /// The steps of one running tactic (design module <c>tactics</c>, HTN-lite): a fixed array filled by
    /// <see cref="ITactic.Plan"/> when the run starts, advanced in order by <see cref="TacticsModule"/>.
    /// </summary>
    public sealed class TacticPlan
    {
        /// <summary>Most steps of a plan.</summary>
        public const int MaxSteps = 8;

        private readonly TacticStep[] _steps = new TacticStep[MaxSteps];

        /// <summary>Steps in the plan.</summary>
        public int Count { get; private set; }

        /// <summary>The step at <paramref name="index"/>.</summary>
        public TacticStep this[int index] => _steps[index];

        /// <summary>Empties the plan.</summary>
        public void Clear() => Count = 0;

        /// <summary>Appends a step.</summary>
        /// <exception cref="InvalidOperationException">The plan is full.</exception>
        public TacticPlan Add(TacticStepKind kind, int arg, int timeout = 0)
        {
            if (Count >= MaxSteps)
            {
                throw new InvalidOperationException("A tactic plan holds at most " + MaxSteps + " steps.");
            }

            _steps[Count++] = new TacticStep { Kind = kind, Arg = arg, Timeout = timeout };
            return this;
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.Add(_steps.Length);
            for (int i = 0; i < _steps.Length; i++)
            {
                _steps[i].WriteState(writer);
            }

            writer.Add(Count);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            reader.ExpectCount(_steps.Length);
            for (int i = 0; i < _steps.Length; i++)
            {
                _steps[i].ReadState(reader);
            }

            Count = reader.ReadInt();
        }
    }
}
