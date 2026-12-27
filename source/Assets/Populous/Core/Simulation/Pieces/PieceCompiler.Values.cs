using System;
using System.Collections.Generic;
using Populous.Data.Definitions;
using Populous.Data.Pieces;

namespace Populous.Simulation.Pieces
{
    // The argument readers of PieceCompiler: values, parameters, choices, flags, definitions, lists and curves.
    public sealed partial class PieceCompiler
    {
        private int Value(PieceParam parameter, PieceArgs node, string path, ParamScope scope, int slot)
        {
            if (node != null && node.IsParameter)
            {
                return Parameter(parameter, node.Text.Substring(1), path, scope, slot);
            }

            if (node == null || node.Kind == PieceArgsKind.Null)
            {
                if (parameter.Required)
                {
                    Error(path, "required");
                }

                return parameter.Default;
            }

            switch (parameter.Type)
            {
                case PieceParamType.Int:
                    return IntOf(node, parameter.Default, parameter.Min, parameter.Max, path);
                case PieceParamType.Bool:
                    return BoolOf(node, parameter.Default != 0, path) ? 1 : 0;
                case PieceParamType.Choice:
                    return ChoiceOf(node, parameter.Choices, parameter.Default, path);
                case PieceParamType.Definition:
                    return Definition(node, parameter.DefinitionSection, path);
                case PieceParamType.Effect:
                    return Definition(node, "effects", path);
                case PieceParamType.Selector:
                    return CompileSelector(node, path);
                case PieceParamType.IntList:
                    return IntList(node, parameter.Min, parameter.Max, path);
                case PieceParamType.Curve:
                    return Curve(node, path);
                case PieceParamType.Script:
                    return TextOf(node, path) is string script ? Tables.Scripts.Intern(script) : -1;
                case PieceParamType.Actions:
                    // Nested uses read the shared pool: "$name" works in top-level arguments only (an instance copies those).
                    return CompileActions(node, path);
                case PieceParamType.Cue:
                    return TextOf(node, path) is string cue && DefinitionId.IsValid(cue) ? Tables.Cues.Intern(cue) : BadCue(path, node);
                default:
                    Error(path, "unsupported parameter type " + parameter.Type);
                    return 0;
            }
        }

        private int Parameter(PieceParam parameter, string name, string path, ParamScope scope, int slot)
        {
            int index = scope == null ? -1 : scope.IndexOf(name, out PieceParamType type);
            if (index < 0)
            {
                Error(path, "no instance parameter \"$" + name + "\" here");
                return parameter.Default;
            }

            scope.IndexOf(name, out PieceParamType declared);
            bool fits = declared == parameter.Type || (declared == PieceParamType.Definition && parameter.Type == PieceParamType.Effect)
                || (declared == PieceParamType.Int && parameter.Type == PieceParamType.Choice)
                || (declared == PieceParamType.Actions && parameter.Type == PieceParamType.Int);
            if (!fits)
            {
                Error(path, "\"$" + name + "\" is a " + declared + ", a " + parameter.Type + " is needed");
            }

            scope.Patches.Add((slot, index));
            return scope.Defaults[index];
        }

        private int BadCue(string path, PieceArgs node)
        {
            Error(path, "invalid cue id " + node);
            return -1;
        }

        /// <summary>A number within bounds (errors outside).</summary>
        public int IntOf(PieceArgs node, int fallback, int min, int max, string path)
        {
            if (node == null || node.Kind == PieceArgsKind.Null)
            {
                return fallback;
            }

            if (node.Kind != PieceArgsKind.Int && node.Kind != PieceArgsKind.Bool)
            {
                Error(path, "expected a number, got " + node);
                return fallback;
            }

            if (node.Number < min)
            {
                Error(path, node.Number + " < min " + min);
                return min;
            }

            if (node.Number > max)
            {
                Error(path, node.Number + " > max " + max);
                return max;
            }

            return (int)node.Number;
        }

        private bool BoolOf(PieceArgs node, bool fallback, string path)
        {
            if (node == null || node.Kind == PieceArgsKind.Null)
            {
                return fallback;
            }

            if (node.Kind == PieceArgsKind.Bool || (node.Kind == PieceArgsKind.Int && (node.Number == 0 || node.Number == 1)))
            {
                return node.Number != 0;
            }

            Error(path, "expected true or false, got " + node);
            return fallback;
        }

        private string TextOf(PieceArgs node, string path)
        {
            if (node.Kind == PieceArgsKind.Text)
            {
                return node.Text;
            }

            Error(path, "expected a text, got " + node);
            return null;
        }

        private int ChoiceOf(PieceArgs node, string[] choices, int fallback, string path)
        {
            if (node == null || node.Kind == PieceArgsKind.Null)
            {
                return fallback;
            }

            if (node.Kind == PieceArgsKind.Text)
            {
                int index = Array.IndexOf(choices, node.Text);
                if (index >= 0)
                {
                    return index;
                }
            }

            Error(path, node + " is not one of " + string.Join(", ", choices));
            return fallback;
        }

        private static string[] CopyOf(IReadOnlyList<string> names)
        {
            var copy = new string[names.Count];
            for (int i = 0; i < copy.Length; i++)
            {
                copy[i] = names[i];
            }

            return copy;
        }

        private int FlagsOf(PieceArgs node, string[] names, int fallback, string path)
        {
            if (node == null || node.Kind == PieceArgsKind.Null)
            {
                return fallback;
            }

            if (node.Kind == PieceArgsKind.Text)
            {
                node = PieceArgs.ListOf(node);
            }

            if (node.Kind != PieceArgsKind.List)
            {
                Error(path, "expected a list of names");
                return fallback;
            }

            int flags = 0;
            for (int i = 0; i < node.Count; i++)
            {
                int bit = ChoiceOf(node.Items[i], names, -1, path + "[" + i + "]");
                if (bit >= 0)
                {
                    flags |= 1 << bit;
                }
            }

            return flags;
        }

        private RelationMask RelationOf(PieceArgs node, string path)
        {
            int flags = FlagsOf(node, RelationNames, 1 << 1, path);
            return (flags & (1 << 5)) != 0 ? RelationMask.Any : (RelationMask)(flags & (int)RelationMask.Any);
        }

        private int Definition(PieceArgs node, string section, string path)
        {
            string id = TextOf(node, path);
            if (id == null)
            {
                return -1;
            }

            int index = IndexIn(section, id);
            if (index < 0)
            {
                Error(path, "no " + section + " \"" + id + "\"");
            }

            return index;
        }

        private int OptionalDefinition(PieceArgs node, string section, string path) =>
            node == null || node.Kind == PieceArgsKind.Null ? -1 : Definition(node, section, path);

        private int DefinitionList(PieceArgs node, string section, string path)
        {
            if (node == null || node.Kind == PieceArgsKind.Null)
            {
                return -1;
            }

            if (node.Kind != PieceArgsKind.List)
            {
                Error(path, "expected a list of " + section + " ids");
                return -1;
            }

            var values = new List<int> { node.Count };
            for (int i = 0; i < node.Count; i++)
            {
                values.Add(Definition(node.Items[i], section, path + "[" + i + "]"));
            }

            return Tables.Pool.Append(values);
        }

        private int IntList(PieceArgs node, int min, int max, string path)
        {
            if (node.Kind != PieceArgsKind.List)
            {
                Error(path, "expected a list of numbers");
                return -1;
            }

            var values = new List<int> { node.Count };
            for (int i = 0; i < node.Count; i++)
            {
                values.Add(IntOf(node.Items[i], 0, min, max, path + "[" + i + "]"));
            }

            return Tables.Pool.Append(values);
        }

        private int Curve(PieceArgs node, string path)
        {
            if (node.Kind != PieceArgsKind.List)
            {
                Error(path, "expected a list of [x, y] pairs");
                return -1;
            }

            var values = new List<int> { node.Count };
            for (int i = 0; i < node.Count; i++)
            {
                PieceArgs pair = node.Items[i];
                string itemPath = path + "[" + i + "]";
                if (pair.Kind != PieceArgsKind.List || pair.Count != 2)
                {
                    Error(itemPath, "expected [x, y]");
                    values.Add(0);
                    values.Add(0);
                    continue;
                }

                values.Add(IntOf(pair.Items[0], 0, int.MinValue, int.MaxValue, itemPath));
                values.Add(IntOf(pair.Items[1], 0, int.MinValue, int.MaxValue, itemPath));
            }

            return Tables.Pool.Append(values);
        }

        private PieceUse UseOf(PieceArgs node, string path)
        {
            if (node.Kind != PieceArgsKind.Object || node.Get("piece") is not PieceArgs piece || piece.Kind != PieceArgsKind.Text)
            {
                Error(path, "expected { \"piece\": …, \"args\": { … } }");
                return null;
            }

            for (int i = 0; i < node.Count; i++)
            {
                if (node.Keys[i] != "piece" && node.Keys[i] != "args")
                {
                    Error(path + "." + node.Keys[i], "unknown field of a piece use");
                }
            }

            PieceArgs args = node.Get("args") ?? PieceArgs.Empty;
            if (args.Kind != PieceArgsKind.Object)
            {
                Error(path + ".args", "expected an object");
                return null;
            }

            return new PieceUse(piece.Text, args);
        }
    }
}
