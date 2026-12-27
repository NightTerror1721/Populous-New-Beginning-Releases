using System;

namespace Populous.AI
{
    /// <summary>
    /// Id of an AI module (AI design, layer by layer). Built-in ids are below 1000; a mod registers its own modules from
    /// <see cref="FirstModId"/> up. Ids are stable: they appear in saves, traces and Lua (<c>ai.modules</c>).
    /// </summary>
    public readonly struct AiModuleId : IEquatable<AiModuleId>
    {
        /// <summary>First id free for mods.</summary>
        public const ushort FirstModId = 1000;

        /// <summary>Wraps a raw id.</summary>
        public AiModuleId(ushort value) => Value = value;

        /// <summary>Raw id; 0 = none.</summary>
        public ushort Value { get; }

        /// <summary>No module (tasks created by a script).</summary>
        public static AiModuleId None => default;

        /// <summary>Knowledge: what the tribe sees and remembers.</summary>
        public static AiModuleId Perception => new AiModuleId(1);

        /// <summary>Knowledge: regions, reachability, build spots, resource clusters.</summary>
        public static AiModuleId MapAnalysis => new AiModuleId(2);

        /// <summary>Knowledge: influence grids.</summary>
        public static AiModuleId Influence => new AiModuleId(3);

        /// <summary>Knowledge: what the tribe can build, train and cast.</summary>
        public static AiModuleId Capabilities => new AiModuleId(4);

        /// <summary>Knowledge: value and power in mana equivalent.</summary>
        public static AiModuleId Valuation => new AiModuleId(5);

        /// <summary>Knowledge: threats and their severity.</summary>
        public static AiModuleId Threats => new AiModuleId(6);

        /// <summary>Strategy: goals, posture, target, directives.</summary>
        public static AiModuleId Strategist => new AiModuleId(10);

        /// <summary>Strategy: running tactic plans.</summary>
        public static AiModuleId Tactics => new AiModuleId(11);

        /// <summary>Strategy: generated opening.</summary>
        public static AiModuleId Openings => new AiModuleId(12);

        // 13 is free: adaptation to what worked is TacticStats inside Tactics, not a module of its own.

        /// <summary>Operations: base layout.</summary>
        public static AiModuleId Base => new AiModuleId(20);

        /// <summary>Operations: economy (housing, people, worship).</summary>
        public static AiModuleId Economy => new AiModuleId(21);

        /// <summary>Operations: wood.</summary>
        public static AiModuleId Wood => new AiModuleId(22);

        /// <summary>Operations: construction.</summary>
        public static AiModuleId Construction => new AiModuleId(23);

        /// <summary>Operations: training.</summary>
        public static AiModuleId Training => new AiModuleId(24);

        /// <summary>Operations: defence.</summary>
        public static AiModuleId Defence => new AiModuleId(25);

        /// <summary>Operations: military.</summary>
        public static AiModuleId Military => new AiModuleId(26);

        /// <summary>Operations: spells and charging.</summary>
        public static AiModuleId Spells => new AiModuleId(27);

        /// <summary>Operations: the shaman.</summary>
        public static AiModuleId Shaman => new AiModuleId(28);

        /// <summary>Operations: terrain plans.</summary>
        public static AiModuleId Terrain => new AiModuleId(29);

        /// <summary>Operations: vehicles.</summary>
        public static AiModuleId Transport => new AiModuleId(30);

        /// <summary>Operations: scouting.</summary>
        public static AiModuleId Scouting => new AiModuleId(31);

        /// <summary>True for <see cref="None"/>.</summary>
        public bool IsNone => Value == 0;

        /// <inheritdoc />
        public bool Equals(AiModuleId other) => Value == other.Value;

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is AiModuleId other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => Value;

        /// <summary>Equality.</summary>
        public static bool operator ==(AiModuleId a, AiModuleId b) => a.Value == b.Value;

        /// <summary>Inequality.</summary>
        public static bool operator !=(AiModuleId a, AiModuleId b) => a.Value != b.Value;

        /// <inheritdoc />
        public override string ToString() => "module " + Value;
    }
}
