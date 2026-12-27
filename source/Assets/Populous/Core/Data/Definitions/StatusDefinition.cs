using System;
using System.Collections.Generic;
using Populous.Data.Pieces;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// A timed status of a unit (plan F10.4, D14): duration, stacking, modifiers, a looping cue on the unit while it lasts and
    /// actions run when it ends.
    /// </summary>
    public sealed class StatusDefinition : IEquatable<StatusDefinition>
    {
        private readonly StatusModifierDefinition[] _modifiers;
        private readonly PieceUse[] _endActions;

        /// <summary>A status.</summary>
        /// <exception cref="ArgumentException">Invalid id, a negative duration or a null entry.</exception>
        public StatusDefinition(string id, int turns, IReadOnlyList<StatusModifierDefinition> modifiers, StatusStackingRule stacking = StatusStackingRule.Refresh,
            string cue = null, IReadOnlyList<PieceUse> endActions = null)
        {
            Id = DefinitionId.Require(id, "status");
            Turns = DefinitionId.NotNegative(turns, id, "turns");
            Stacking = stacking;
            Cue = cue == null ? null : DefinitionId.Require(cue, "status \"" + id + "\" cue");
            _modifiers = new StatusModifierDefinition[modifiers?.Count ?? 0];
            for (int i = 0; i < _modifiers.Length; i++)
            {
                _modifiers[i] = modifiers[i] ?? throw new ArgumentException("status \"" + id + "\": modifier " + i + " is null");
            }

            _endActions = new PieceUse[endActions?.Count ?? 0];
            for (int i = 0; i < _endActions.Length; i++)
            {
                _endActions[i] = endActions[i] ?? throw new ArgumentException("status \"" + id + "\": end action " + i + " is null");
            }
        }

        /// <summary>Stable id ("shield", "hypnotised"…).</summary>
        public string Id { get; }

        /// <summary>Duration in turns (0 = until removed).</summary>
        public int Turns { get; }

        /// <summary>What applying it again does.</summary>
        public StatusStackingRule Stacking { get; }

        /// <summary>Looping cue on the unit while it lasts, or null.</summary>
        public string Cue { get; }

        /// <summary>Modifiers.</summary>
        public IReadOnlyList<StatusModifierDefinition> Modifiers => _modifiers;

        /// <summary>Action pieces run on the unit when the status ends.</summary>
        public IReadOnlyList<PieceUse> EndActions => _endActions;

        /// <inheritdoc />
        public bool Equals(StatusDefinition other)
        {
            if (other == null || Id != other.Id || Turns != other.Turns || Stacking != other.Stacking || Cue != other.Cue
                || _modifiers.Length != other._modifiers.Length || _endActions.Length != other._endActions.Length)
            {
                return false;
            }

            for (int i = 0; i < _modifiers.Length; i++)
            {
                if (!_modifiers[i].Equals(other._modifiers[i]))
                {
                    return false;
                }
            }

            for (int i = 0; i < _endActions.Length; i++)
            {
                if (!_endActions[i].Equals(other._endActions[i]))
                {
                    return false;
                }
            }

            return true;
        }

        /// <inheritdoc />
        public override bool Equals(object obj) => Equals(obj as StatusDefinition);

        /// <inheritdoc />
        public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Id);

        /// <inheritdoc />
        public override string ToString() => "status " + Id;
    }
}
