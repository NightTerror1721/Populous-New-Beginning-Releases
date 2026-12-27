using System;
using System.Collections.Generic;
using Populous.Data.Pieces;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// A phase of an effect (plan F10, D6): it may first wait on a condition piece, checked every <see cref="WaitEveryTurns"/>
    /// turns, and then runs its steps, timed from the phase start.
    /// </summary>
    public sealed class EffectPhaseDefinition : IEquatable<EffectPhaseDefinition>
    {
        private readonly EffectStepDefinition[] _steps;

        /// <summary>A phase.</summary>
        /// <exception cref="ArgumentException">A null step or a wait period below 1.</exception>
        public EffectPhaseDefinition(IReadOnlyList<EffectStepDefinition> steps, PieceUse wait = null, int waitEveryTurns = 1)
        {
            if (waitEveryTurns < 1)
            {
                throw new ArgumentException("a phase waits every 1 turn or more");
            }

            _steps = new EffectStepDefinition[steps?.Count ?? 0];
            for (int i = 0; i < _steps.Length; i++)
            {
                _steps[i] = steps[i] ?? throw new ArgumentException("step " + i + " is null");
            }

            Wait = wait;
            WaitEveryTurns = waitEveryTurns;
        }

        /// <summary>Condition the phase waits on before its steps start (null = starts at once).</summary>
        public PieceUse Wait { get; }

        /// <summary>Turns between checks of <see cref="Wait"/>.</summary>
        public int WaitEveryTurns { get; }

        /// <summary>Steps in run order.</summary>
        public IReadOnlyList<EffectStepDefinition> Steps => _steps;

        /// <inheritdoc />
        public bool Equals(EffectPhaseDefinition other)
        {
            if (other == null || WaitEveryTurns != other.WaitEveryTurns || !Equals(Wait, other.Wait) || _steps.Length != other._steps.Length)
            {
                return false;
            }

            for (int i = 0; i < _steps.Length; i++)
            {
                if (!_steps[i].Equals(other._steps[i]))
                {
                    return false;
                }
            }

            return true;
        }

        /// <inheritdoc />
        public override bool Equals(object obj) => Equals(obj as EffectPhaseDefinition);

        /// <inheritdoc />
        public override int GetHashCode() => _steps.Length;
    }
}
