using System;
using System.Collections.Generic;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// What a waiting person does: <c>behaviour.wait</c> numbers and its <c>idleActions</c> table. The defaults are F7's
    /// exactly.
    /// </summary>
    public sealed class WaitRules : IntRuleSet
    {
        /// <summary>Keys in file order.</summary>
        public static readonly string[] KeyNames =
        {
            "checkEveryTurns", "turnChance32", "turnAwaySteps", "turnTurns", "turnRandomTurns", "actionChance64", "claimEveryTurns",
        };

        private readonly IdleActionDefinition[] _actions;

        /// <summary>The rules (values in <see cref="KeyNames"/> order) and the idle actions.</summary>
        /// <exception cref="ArgumentException">A chance outside its range or a null action.</exception>
        public WaitRules(IReadOnlyList<int> values, IReadOnlyList<IdleActionDefinition> actions)
            : base("behaviour.wait", KeyNames, values)
        {
            if (TurnChance32 > 32 || ActionChance64 > 64)
            {
                throw new ArgumentException("behaviour.wait: turnChance32 must be 0 … 32 and actionChance64 0 … 64");
            }

            _actions = new IdleActionDefinition[actions?.Count ?? 0];
            for (int i = 0; i < _actions.Length; i++)
            {
                _actions[i] = actions[i] ?? throw new ArgumentException("behaviour.wait: idle action " + i + " is null");
            }
        }

        /// <summary>F7's: every 32 turns 13 in 32 turn away ±768 for 4 + rand 28 turns, 3 in 64 an idle action; claims every 8.</summary>
        public static WaitRules Original { get; } = new WaitRules(new[] { 32, 13, 768, 4, 28, 3, 8 }, new[]
        {
            new IdleActionDefinition(UnitRole.Brave, 13),
            new IdleActionDefinition(UnitRole.Warrior, 15, aloneInCell: true),
            new IdleActionDefinition(UnitRole.Firewarrior, 29, aloneInCell: true),
        });

        /// <summary>Turns between checks (a power of two).</summary>
        public int CheckEveryTurns => Value(0);

        /// <summary>Chance in 32 of turning away at a check.</summary>
        public int TurnChance32 => Value(1);

        /// <summary>How far it turns away (angle steps, 2,048 = half a turn).</summary>
        public int TurnAwaySteps => Value(2);

        /// <summary>Shortest turned-away time (turns).</summary>
        public int TurnTurns => Value(3);

        /// <summary>Random extra turned-away turns.</summary>
        public int TurnRandomTurns => Value(4);

        /// <summary>Chance in 64 of an idle action at a check.</summary>
        public int ActionChance64 => Value(5);

        /// <summary>Turns between waiting-space claims of a person without one (a power of two).</summary>
        public int ClaimEveryTurns => Value(6);

        /// <summary>The idle actions, in file order.</summary>
        public IReadOnlyList<IdleActionDefinition> IdleActions => _actions;

        /// <inheritdoc />
        public override bool Equals(object obj)
        {
            var other = obj as WaitRules;
            if (!base.Equals(other) || other._actions.Length != _actions.Length)
            {
                return false;
            }

            for (int i = 0; i < _actions.Length; i++)
            {
                if (!_actions[i].Equals(other._actions[i]))
                {
                    return false;
                }
            }

            return true;
        }

        /// <inheritdoc />
        public override int GetHashCode() => base.GetHashCode() ^ _actions.Length;
    }
}
