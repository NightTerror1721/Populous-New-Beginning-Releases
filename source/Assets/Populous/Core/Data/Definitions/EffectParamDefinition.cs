using System;
using Populous.Data.Pieces;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// An instance parameter of an effect (plan F10, D7): piece arguments of the effect refer to it as <c>"$name"</c> and each
    /// instance gets its value from whoever spawns it (level placement, trigger, spell, script).
    /// </summary>
    public sealed class EffectParamDefinition : IEquatable<EffectParamDefinition>
    {
        /// <summary>Type names a parameter may have (those of piece parameters that fit in one value).</summary>
        public static readonly string[] TypeNames = { "int", "bool", "definition", "effect", "actions", "cue" };

        /// <summary>An instance parameter.</summary>
        /// <exception cref="ArgumentException">Invalid name, unknown type, a roll that is negative or not on an int, or a countdown without a roll.</exception>
        public EffectParamDefinition(string name, string type, PieceArgs defaultValue = null, bool required = false, int roll = 0, bool countdown = false)
        {
            if (string.IsNullOrEmpty(name) || name[0] == '$')
            {
                throw new ArgumentException("an effect parameter needs a name without '$'", nameof(name));
            }

            if (Array.IndexOf(TypeNames, type) < 0)
            {
                throw new ArgumentException("effect parameter \"" + name + "\": unknown type \"" + type + "\"", nameof(type));
            }

            Name = name;
            Type = type;
            Default = defaultValue ?? PieceArgs.Null;
            Required = required;
            if (roll < 0 || (roll > 0 && type != "int"))
            {
                throw new ArgumentException("effect parameter \"" + name + "\": a roll must be positive and on an int", nameof(roll));
            }

            if (countdown && roll <= 0)
            {
                throw new ArgumentException("effect parameter \"" + name + "\": a countdown needs a roll", nameof(countdown));
            }

            Roll = roll;
            Countdown = countdown;
        }

        /// <summary>Name used as <c>"$name"</c>.</summary>
        public string Name { get; }

        /// <summary>One of <see cref="TypeNames"/>.</summary>
        public string Type { get; }

        /// <summary>Value when the spawner gives none (<see cref="PieceArgs.Null"/> = none).</summary>
        public PieceArgs Default { get; }

        /// <summary>A spawn without a value is refused.</summary>
        public bool Required { get; }

        /// <summary>
        /// Above 0: when the spawner gives no value, the instance draws one in 0 … <see cref="Roll"/> − 1 from its own random
        /// stream at spawn (the swamp's check phase) instead of taking <see cref="Default"/>.
        /// </summary>
        public int Roll { get; }

        /// <summary>
        /// With <see cref="Roll"/>: the value kept is the turns left until the draw r comes round, (<see cref="Roll"/> − r) %
        /// <see cref="Roll"/>, not r. The swamp's phase checks when (age + r) % 4 is 0: a step at <c>"$phase"</c> every 4 then
        /// runs on the same turns.
        /// </summary>
        public bool Countdown { get; }

        /// <inheritdoc />
        public bool Equals(EffectParamDefinition other) =>
            other != null && Name == other.Name && Type == other.Type && Default.Equals(other.Default) && Required == other.Required && Roll == other.Roll
                && Countdown == other.Countdown;

        /// <inheritdoc />
        public override bool Equals(object obj) => Equals(obj as EffectParamDefinition);

        /// <inheritdoc />
        public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Name);
    }
}
