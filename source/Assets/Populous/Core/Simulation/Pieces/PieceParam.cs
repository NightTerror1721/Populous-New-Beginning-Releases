using System;
using System.Collections.Generic;

namespace Populous.Simulation.Pieces
{
    /// <summary>One parameter of a piece: name, type, default, range, choices or section.</summary>
    public readonly struct PieceParam
    {
        private PieceParam(string name, PieceParamType type, int fallback, int min, int max, string[] choices, string section, bool required,
            bool optional, bool stepOnly = false)
        {
            Name = name;
            Type = type;
            Default = fallback;
            Min = min;
            Max = max;
            Choices = choices;
            DefinitionSection = section;
            Required = required;
            Optional = optional;
            IsStepOnly = stepOnly;
        }

        /// <summary>Name in the arguments object.</summary>
        public string Name { get; }

        /// <summary>Type.</summary>
        public PieceParamType Type { get; }

        /// <summary>Value when the use leaves it out (ints, bools, choices).</summary>
        public int Default { get; }

        /// <summary>Lowest allowed int.</summary>
        public int Min { get; }

        /// <summary>Highest allowed int.</summary>
        public int Max { get; }

        /// <summary>Names of a choice parameter.</summary>
        public string[] Choices { get; }

        /// <summary>Section of a definition parameter: "units", "buildings", "scenery", "spells", "statuses", "deaths", "projectiles".</summary>
        public string DefinitionSection { get; }

        /// <summary>A use must give it.</summary>
        public bool Required { get; }

        /// <summary>For definitions, effects, selectors, lists and cues: absent is allowed and compiles to −1.</summary>
        public bool Optional { get; }

        /// <summary>
        /// Only an effect step may give it a value other than <see cref="Default"/>: it counts in the piece's state, which an
        /// action list starts afresh each run (the compiler refuses it there).
        /// </summary>
        public bool IsStepOnly { get; }

        /// <summary>This parameter, allowed off its default in effect steps only (<see cref="IsStepOnly"/>).</summary>
        public PieceParam StepOnly() =>
            new PieceParam(Name, Type, Default, Min, Max, Choices, DefinitionSection, Required, Optional, true);

        /// <summary>A number in <paramref name="min"/> … <paramref name="max"/>.</summary>
        public static PieceParam Int(string name, int fallback, int min = int.MinValue, int max = int.MaxValue, bool required = false) =>
            new PieceParam(name, PieceParamType.Int, fallback, min, max, null, null, required, false);

        /// <summary>A bool.</summary>
        public static PieceParam Bool(string name, bool fallback = false) =>
            new PieceParam(name, PieceParamType.Bool, fallback ? 1 : 0, 0, 1, null, null, false, false);

        /// <summary>One of <paramref name="choices"/> (the default is the first).</summary>
        public static PieceParam Choice(string name, params string[] choices) =>
            new PieceParam(name, PieceParamType.Choice, 0, 0, choices.Length - 1, choices, null, false, false);

        /// <summary>A definition id of <paramref name="section"/>.</summary>
        public static PieceParam Definition(string name, string section, bool required = true) =>
            new PieceParam(name, PieceParamType.Definition, -1, -1, int.MaxValue, null, section, required, !required);

        /// <summary>A selector.</summary>
        public static PieceParam Selector(string name, bool required = true) =>
            new PieceParam(name, PieceParamType.Selector, -1, -1, int.MaxValue, null, null, required, !required);

        /// <summary>A list of numbers.</summary>
        public static PieceParam IntList(string name, int min = int.MinValue, int max = int.MaxValue) =>
            new PieceParam(name, PieceParamType.IntList, -1, min, max, null, null, false, true);

        /// <summary>A curve of (x, y) pairs.</summary>
        public static PieceParam Curve(string name) =>
            new PieceParam(name, PieceParamType.Curve, -1, int.MinValue, int.MaxValue, null, null, false, true);

        /// <summary>An effect id.</summary>
        public static PieceParam Effect(string name, bool required = true) =>
            new PieceParam(name, PieceParamType.Effect, -1, -1, int.MaxValue, null, null, required, !required);

        /// <summary>A script reference.</summary>
        public static PieceParam Script(string name) =>
            new PieceParam(name, PieceParamType.Script, -1, -1, int.MaxValue, null, null, true, false);

        /// <summary>A list of action or reward uses.</summary>
        public static PieceParam Actions(string name, bool required = true) =>
            new PieceParam(name, PieceParamType.Actions, -1, -1, int.MaxValue, null, null, required, !required);

        /// <summary>A cue id.</summary>
        public static PieceParam Cue(string name, bool required = true) =>
            new PieceParam(name, PieceParamType.Cue, -1, -1, int.MaxValue, null, null, required, !required);
    }
}
