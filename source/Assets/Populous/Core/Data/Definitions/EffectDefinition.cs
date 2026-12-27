using System;
using System.Collections.Generic;
using Populous.Data.Pieces;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// An effect (plan F10.2, D5–D7): an entity that lives for a number of turns and runs phases of timed piece steps. Spells,
    /// level placements, triggers, rewards and scripts spawn effects; pure visuals are effects whose only step is a cue.
    /// </summary>
    public sealed class EffectDefinition : IEquatable<EffectDefinition>
    {
        /// <summary>Anchor names: where the effect stands (target point, origin, a followed entity, its mover).</summary>
        public static readonly string[] AnchorNames = { "target", "origin", "follow", "mover" };

        private readonly EffectParamDefinition[] _params;
        private readonly EffectPhaseDefinition[] _phases;
        private readonly string[] _tags;

        /// <summary>An effect.</summary>
        /// <exception cref="ArgumentException">Invalid id, a negative lifetime, an unknown anchor, a null entry, a parameter listed twice or an empty tag.</exception>
        public EffectDefinition(string id, int lifetimeTurns, IReadOnlyList<EffectPhaseDefinition> phases,
            IReadOnlyList<EffectParamDefinition> parameters = null, string anchor = "target", PieceUse mover = null, PieceUse end = null,
            bool persistent = false, IReadOnlyList<string> tags = null, EffectRemovalDefinition ownerRemoval = null)
        {
            Id = DefinitionId.Require(id, "effect");
            LifetimeTurns = DefinitionId.NotNegative(lifetimeTurns, id, "lifetimeTurns");
            Anchor = anchor ?? "target";
            if (Array.IndexOf(AnchorNames, Anchor) < 0)
            {
                throw new ArgumentException("effect \"" + id + "\": unknown anchor \"" + Anchor + "\"");
            }

            _phases = new EffectPhaseDefinition[phases?.Count ?? 0];
            for (int i = 0; i < _phases.Length; i++)
            {
                _phases[i] = phases[i] ?? throw new ArgumentException("effect \"" + id + "\": phase " + i + " is null");
            }

            _params = new EffectParamDefinition[parameters?.Count ?? 0];
            var names = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < _params.Length; i++)
            {
                _params[i] = parameters[i] ?? throw new ArgumentException("effect \"" + id + "\": parameter " + i + " is null");
                if (!names.Add(_params[i].Name))
                {
                    throw new ArgumentException("effect \"" + id + "\": parameter \"" + _params[i].Name + "\" is listed twice");
                }
            }

            _tags = new string[tags?.Count ?? 0];
            for (int i = 0; i < _tags.Length; i++)
            {
                _tags[i] = string.IsNullOrEmpty(tags[i]) ? throw new ArgumentException("effect \"" + id + "\": tag " + i + " is empty") : tags[i];
            }

            Mover = mover;
            End = end;
            Persistent = persistent;
            OwnerRemoval = ownerRemoval;
        }

        /// <summary>Stable id ("spell-blast", "explosion-1"…).</summary>
        public string Id { get; }

        /// <summary>The effect ends after this many turns (0 = when its phases are done or a piece ends it).</summary>
        public int LifetimeTurns { get; }

        /// <summary>One of <see cref="AnchorNames"/>.</summary>
        public string Anchor { get; }

        /// <summary>Mover piece that steers the effect each turn, or null.</summary>
        public PieceUse Mover { get; }

        /// <summary>Condition piece that ends the effect when met, or null.</summary>
        public PieceUse End { get; }

        /// <summary>
        /// True when the effect stays once its phases are done, until something ends it (an effect with no lifetime; the
        /// original's state 11 things, such as the level's reeds and mists).
        /// </summary>
        public bool Persistent { get; }

        /// <summary>Tags other systems match (<c>"ends-on-site-levelling"</c>: a reincarnation site's levelling ends it).</summary>
        public IReadOnlyList<string> Tags => _tags;

        /// <summary>How its owner may remove it, or null when it cannot.</summary>
        public EffectRemovalDefinition OwnerRemoval { get; }

        /// <summary>Instance parameters (<c>"$name"</c> in arguments).</summary>
        public IReadOnlyList<EffectParamDefinition> Params => _params;

        /// <summary>Phases in run order.</summary>
        public IReadOnlyList<EffectPhaseDefinition> Phases => _phases;

        /// <inheritdoc />
        public bool Equals(EffectDefinition other)
        {
            if (other == null || Id != other.Id || LifetimeTurns != other.LifetimeTurns || Anchor != other.Anchor || !Equals(Mover, other.Mover)
                || !Equals(End, other.End) || Persistent != other.Persistent || !Equals(OwnerRemoval, other.OwnerRemoval)
                || _tags.Length != other._tags.Length || _params.Length != other._params.Length || _phases.Length != other._phases.Length)
            {
                return false;
            }

            for (int i = 0; i < _tags.Length; i++)
            {
                if (_tags[i] != other._tags[i])
                {
                    return false;
                }
            }

            for (int i = 0; i < _params.Length; i++)
            {
                if (!_params[i].Equals(other._params[i]))
                {
                    return false;
                }
            }

            for (int i = 0; i < _phases.Length; i++)
            {
                if (!_phases[i].Equals(other._phases[i]))
                {
                    return false;
                }
            }

            return true;
        }

        /// <inheritdoc />
        public override bool Equals(object obj) => Equals(obj as EffectDefinition);

        /// <inheritdoc />
        public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Id);

        /// <inheritdoc />
        public override string ToString() => "effect " + Id;
    }
}
