using System;
using System.Collections.Generic;
using Populous.Data.Definitions;
using Populous.Data.Pieces;
using Populous.Simulation.Pieces;

namespace Populous.Simulation.Effects
{
    /// <summary>
    /// Every effect definition of a match compiled (plan F10.2): phases, steps and the layout of each instance's state block.
    /// Indices are the definitions' order in the content.
    /// </summary>
    public sealed class CompiledEffects
    {
        private static readonly string[] AnchorNames = EffectDefinition.AnchorNames;

        private readonly CompiledEffect[] _effects;
        private readonly CompiledPhase[] _phases;
        private readonly CompiledStep[] _steps;

        private CompiledEffects(CompiledEffect[] effects, CompiledPhase[] phases, CompiledStep[] steps)
        {
            _effects = effects;
            _phases = phases;
            _steps = steps;
        }

        /// <summary>Effects.</summary>
        public int Count => _effects.Length;

        /// <summary>Effect <paramref name="index"/>.</summary>
        public CompiledEffect this[int index] => _effects[index];

        /// <summary>Phase <paramref name="index"/>.</summary>
        public ref readonly CompiledPhase Phase(int index) => ref _phases[index];

        /// <summary>Step <paramref name="index"/>.</summary>
        public ref readonly CompiledStep Step(int index) => ref _steps[index];

        /// <summary>The largest state block.</summary>
        public int MaxStateWords { get; private set; }

        /// <summary>Compiles every effect of <paramref name="definitions"/> (errors go to the compiler).</summary>
        public static CompiledEffects Compile(PieceCompiler compiler, IReadOnlyList<EffectDefinition> definitions)
        {
            var effects = new CompiledEffect[definitions.Count];
            var phases = new List<CompiledPhase>();
            var steps = new List<CompiledStep>();
            int maxState = 0;
            for (int e = 0; e < definitions.Count; e++)
            {
                EffectDefinition definition = definitions[e];
                string path = "effects[" + e + "]";
                var compiled = new CompiledEffect(definition.Id)
                {
                    LifetimeTurns = definition.LifetimeTurns,
                    Persistent = definition.Persistent,
                    Anchor = (EffectAnchor)Array.IndexOf(AnchorNames, definition.Anchor),
                    Tags = ToArray(definition.Tags),
                };
                if (definition.OwnerRemoval != null)
                {
                    compiled.OwnerRemovalRange = definition.OwnerRemoval.RangeCells;
                    compiled.OwnerRemovalCue = definition.OwnerRemoval.Cue == null ? -1 : compiler.Tables.Cues.Intern(definition.OwnerRemoval.Cue);
                }

                ParamScope scope = Scope(compiler, definition, path, compiled);
                int state = 0;
                compiled.ArgsStart = compiler.Tables.Pool.Count;
                if (definition.Mover != null)
                {
                    compiled.Mover = compiler.Compile(definition.Mover, path + ".mover", PieceFamily.Mover, scope);
                    compiled.MoverStateOffset = state;
                    state += compiled.Mover.StateWords;
                }
                else
                {
                    compiled.Mover = CompiledPiece.None;
                }

                if (definition.End != null)
                {
                    compiled.End = compiler.Compile(definition.End, path + ".end", PieceFamily.Condition, scope);
                    compiled.EndStateOffset = state;
                    state += CompiledEffect.ProgressWords + compiled.End.StateWords;
                }
                else
                {
                    compiled.End = CompiledPiece.None;
                }

                if (compiled.Anchor == EffectAnchor.Mover && !compiled.Mover.IsSet)
                {
                    compiler.Error(path + ".anchor", "\"mover\" needs a mover piece");
                }

                compiled.FirstPhase = phases.Count;
                compiled.PhaseCount = definition.Phases.Count;
                for (int p = 0; p < definition.Phases.Count; p++)
                {
                    EffectPhaseDefinition phase = definition.Phases[p];
                    string phasePath = path + ".phases[" + p + "]";
                    CompiledPiece wait = CompiledPiece.None;
                    int waitState = state;
                    if (phase.Wait != null)
                    {
                        wait = compiler.Compile(phase.Wait, phasePath + ".wait", PieceFamily.Condition, scope);
                        state += CompiledEffect.ProgressWords + wait.StateWords;
                    }

                    int firstStep = steps.Count;
                    for (int s = 0; s < phase.Steps.Count; s++)
                    {
                        EffectStepDefinition step = phase.Steps[s];
                        string stepPath = phasePath + ".steps[" + s + "]";
                        int atParam = -1;
                        int at = 0;
                        if (step.At.IsParameter)
                        {
                            atParam = scope.IndexOf(step.At.Text.Substring(1), out PieceParamType type);
                            if (atParam < 0 || type != PieceParamType.Int)
                            {
                                compiler.Error(stepPath + ".at", "\"" + step.At.Text + "\" is not an int parameter of the effect");
                                atParam = -1;
                            }
                        }
                        else
                        {
                            at = (int)step.At.Number;
                        }

                        if (step.Until >= 0 && step.Until < at)
                        {
                            compiler.Error(stepPath + ".until", "ends before it starts");
                        }

                        CompiledPiece piece = compiler.Compile(step.Use, stepPath, PieceFamily.Action, scope);
                        steps.Add(new CompiledStep(at, atParam, step.Every, step.Until, step.MaxHits, piece, state, step.EndsPhase));
                        state += 1 + piece.StateWords;
                    }

                    phases.Add(new CompiledPhase(wait, phase.WaitEveryTurns, waitState, firstStep, phase.Steps.Count));
                }

                compiled.ArgsLength = compiler.Tables.Pool.Count - compiled.ArgsStart;
                var patches = new (int Offset, int Param)[scope.Patches.Count];
                for (int i = 0; i < patches.Length; i++)
                {
                    patches[i] = (scope.Patches[i].Offset - compiled.ArgsStart, scope.Patches[i].Param);
                }

                compiled.Patches = patches;
                compiled.StateWords = state;
                maxState = Math.Max(maxState, state);
                effects[e] = compiled;
            }

            return new CompiledEffects(effects, phases.ToArray(), steps.ToArray()) { MaxStateWords = maxState };
        }

        private static ParamScope Scope(PieceCompiler compiler, EffectDefinition definition, string path, CompiledEffect compiled)
        {
            int count = definition.Params.Count;
            var names = new string[count];
            var types = new PieceParamType[count];
            var defaults = new int[count];
            var required = new bool[count];
            var rolls = new int[count];
            var countdowns = new bool[count];
            for (int i = 0; i < count; i++)
            {
                EffectParamDefinition parameter = definition.Params[i];
                string paramPath = path + ".params[" + i + "]";
                names[i] = parameter.Name;
                types[i] = TypeOf(parameter.Type);
                required[i] = parameter.Required;
                rolls[i] = parameter.Roll;
                countdowns[i] = parameter.Countdown;
                defaults[i] = DefaultOf(compiler, types[i], parameter.Default, paramPath + ".default");
            }

            compiled.ParamCount = count;
            compiled.ParamDefaults = defaults;
            compiled.ParamRequired = required;
            compiled.ParamRolls = rolls;
            compiled.ParamCountdowns = countdowns;
            compiled.ParamNames = names;
            return new ParamScope(names, types, defaults);
        }

        private static string[] ToArray(IReadOnlyList<string> values)
        {
            var array = new string[values.Count];
            for (int i = 0; i < array.Length; i++)
            {
                array[i] = values[i];
            }

            return array;
        }

        /// <summary>The piece parameter type of an effect parameter type name.</summary>
        public static PieceParamType TypeOf(string type)
        {
            switch (type)
            {
                case "bool":
                    return PieceParamType.Bool;
                case "definition":
                    return PieceParamType.Definition;
                case "effect":
                    return PieceParamType.Effect;
                case "actions":
                    return PieceParamType.Actions;
                case "cue":
                    return PieceParamType.Cue;
                default:
                    return PieceParamType.Int;
            }
        }

        private static int DefaultOf(PieceCompiler compiler, PieceParamType type, PieceArgs value, string path)
        {
            if (value.Kind == PieceArgsKind.Null)
            {
                return type == PieceParamType.Int || type == PieceParamType.Bool ? 0 : -1;
            }

            switch (type)
            {
                case PieceParamType.Int:
                    return compiler.IntOf(value, 0, int.MinValue, int.MaxValue, path);
                case PieceParamType.Bool:
                    return value.Number != 0 ? 1 : 0;
                case PieceParamType.Effect:
                    return compiler.IndexIn("effects", value.Text);
                case PieceParamType.Actions:
                    return compiler.CompileActions(value, path);
                case PieceParamType.Cue:
                    return value.Kind == PieceArgsKind.Text ? compiler.Tables.Cues.Intern(value.Text) : -1;
                default:
                    compiler.Error(path, "a definition parameter has no default");
                    return -1;
            }
        }
    }
}
