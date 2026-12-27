using System.Collections.Generic;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// People on fire: <c>behaviour.burning</c>. The volcano's blast and hot lava set people on fire.
    /// </summary>
    public sealed class BurningRules : IntRuleSet
    {
        /// <summary>Keys in file order.</summary>
        public static readonly string[] KeyNames = { "turns", "speed", "headingEvery", "lifeShift", "smokeTurns" };

        /// <summary>The rules (values in <see cref="KeyNames"/> order).</summary>
        public BurningRules(IReadOnlyList<int> values)
            : base("behaviour.burning", KeyNames, values)
        {
        }

        /// <summary>
        /// The original's: 70 turns at speed 110, a new random heading every 8 turns, a life loss of the type's full life
        /// &gt;&gt; 5 a turn, the smoke trail kept at 4 turns.
        /// </summary>
        public static BurningRules Original { get; } = new BurningRules(new[] { 70, 110, 8, 5, 4 });

        /// <summary>Turns a person burns before it goes back to its default activity (when it is still alive).</summary>
        public int Turns => Value(0);

        /// <summary>Running speed (world units per turn, like a unit's speed).</summary>
        public int Speed => Value(1);

        /// <summary>A new random heading every this many turns.</summary>
        public int HeadingEvery => Value(2);

        /// <summary>Each turn the person loses its full life &gt;&gt; this (bloodlust's toughness divides it further).</summary>
        public int LifeShift => Value(3);

        /// <summary>The smoke trail is kept at this many turns while it burns.</summary>
        public int SmokeTurns => Value(4);
    }
}
