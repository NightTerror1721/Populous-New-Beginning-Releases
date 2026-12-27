using System.Collections.Generic;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// People knocked off their feet: <c>behaviour.launch</c>. Landing; control back. Frictions and caps are the movement
    /// record's (<see cref="PushProfile"/>).
    /// </summary>
    public sealed class LaunchRules : IntRuleSet
    {
        /// <summary>Keys in file order.</summary>
        public static readonly string[] KeyNames =
        {
            "gravity", "tumble", "flightSoundUp", "landSoundSpeed", "fallDamageSpeed", "fallDamage", "recoverDivisor", "airMove32",
        };

        /// <summary>The rules (values in <see cref="KeyNames"/> order).</summary>
        public LaunchRules(IReadOnlyList<int> values)
            : base("behaviour.launch", KeyNames, values)
        {
        }

        /// <summary>
        /// The original's: gravity 32 a half-step, a tumble of 0x93 steps a turn in the air, the flight sound 0xc4 while going
        /// up at 0x5b or more, the landing sound at vy &lt; −99, the fall damage at vy &lt; −199, control back at |v|² ≤ base²
        /// + base / 4, the whole speed across in the air (32 / 32).
        /// </summary>
        public static LaunchRules Original { get; } = new LaunchRules(new[] { 32, 0x93, 0x5b, 100, 200, 700, 4, 32 });

        /// <summary>The default of <c>behaviour.launch</c>: the original's (back to the original's values).</summary>
        public static LaunchRules Default => Original;

        /// <summary>Height units a half-step taken off the vertical speed (twice a turn in the air).</summary>
        public int Gravity => Value(0);

        /// <summary>Heading steps a turn a person tumbles by in the air.</summary>
        public int Tumble => Value(1);

        /// <summary>A person's flight sound (0xc4; 1.5 0xc9) plays each turn in the air while its vertical speed is at least this (0x5b).</summary>
        public int FlightSoundUp => Value(2);

        /// <summary>On land coming down at this or faster the landing sound plays (vy &lt; −99; shaman 0x1b, wild none, others 9).</summary>
        public int LandSoundSpeed => Value(3);

        /// <summary>On land coming down at this or faster it takes <see cref="FallDamage"/> (vy &lt; −199).</summary>
        public int FallDamageSpeed => Value(4);

        /// <summary>The fall damage, through the shield.</summary>
        public int FallDamage => Value(5);

        /// <summary>Control comes back on a walkable cell at |v|² ≤ base² + base / this.</summary>
        public int RecoverDivisor => Value(6);

        /// <summary>
        /// Share (of 32) of its speed across a person in the air covers each half-step: 32 = the original's pos += v. The
        /// game's content keeps it (a mod may slow the flight across; the vertical motion, the landing and the slide keep the whole speed).
        /// </summary>
        public int AirMove32 => Value(7);
    }
}
