using System;
using System.Collections.Generic;

namespace Populous.Data.Scripts
{
    /// <summary>
    /// A script attached to something (ARCHITECTURE §3.11): the level, a tribe or one element (a placement, a trigger,
    /// a discovery). <see cref="Script"/> is a content id such as <c>"campaign/door"</c> or <c>"original/cpscr010"</c>,
    /// resolved by the scripting phase (F15), never a file path; <see cref="Parameters"/> configure one use of a shared
    /// script. Only data: which hooks exist and their arguments are defined by F15.
    /// </summary>
    public readonly struct ScriptRef : IEquatable<ScriptRef>
    {
        private static readonly KeyValuePair<string, ScriptParameter>[] NoParameters = new KeyValuePair<string, ScriptParameter>[0];

        private readonly KeyValuePair<string, ScriptParameter>[] _parameters;

        /// <summary>A reference to <paramref name="script"/> with optional parameters (any order; stored sorted by key).</summary>
        /// <exception cref="ArgumentException">The id is not a valid script id, or a parameter key is invalid or repeated.</exception>
        public ScriptRef(string script, IReadOnlyList<KeyValuePair<string, ScriptParameter>> parameters = null)
        {
            if (!IsValidScriptId(script))
            {
                throw new ArgumentException("invalid script id \"" + script + "\" (lower-case letters, digits, '-', '_', '.' and "
                    + "'/' between non-empty parts)", nameof(script));
            }

            Script = script;
            if (parameters == null || parameters.Count == 0)
            {
                _parameters = NoParameters;
                return;
            }

            var sorted = new KeyValuePair<string, ScriptParameter>[parameters.Count];
            for (int i = 0; i < sorted.Length; i++)
            {
                KeyValuePair<string, ScriptParameter> parameter = parameters[i];
                if (!IsValidParameterKey(parameter.Key))
                {
                    throw new ArgumentException("invalid parameter name \"" + parameter.Key + "\" of script " + script, nameof(parameters));
                }

                sorted[i] = parameter;
            }

            Array.Sort(sorted, (a, b) => string.CompareOrdinal(a.Key, b.Key));
            for (int i = 1; i < sorted.Length; i++)
            {
                if (string.Equals(sorted[i - 1].Key, sorted[i].Key, StringComparison.Ordinal))
                {
                    throw new ArgumentException("parameter " + sorted[i].Key + " of script " + script + " is given twice", nameof(parameters));
                }
            }

            _parameters = sorted;
        }

        /// <summary>No script: <c>default(ScriptRef)</c>.</summary>
        public static ScriptRef None => default;

        /// <summary>True when no script is attached.</summary>
        public bool IsNone => Script == null;

        /// <summary>The script id, or null for <see cref="None"/>.</summary>
        public string Script { get; }

        /// <summary>Parameters sorted by key (ordinal), keys unique. Empty for <see cref="None"/>.</summary>
        public IReadOnlyList<KeyValuePair<string, ScriptParameter>> Parameters => _parameters ?? NoParameters;

        /// <summary>
        /// True for an id made of non-empty parts separated by '/', each part of lower-case letters, digits, '-', '_' and
        /// '.', and no part "." or "..": a content id, never a path that could leave the content folder.
        /// </summary>
        public static bool IsValidScriptId(string id)
        {
            if (string.IsNullOrEmpty(id) || id.Length > 128)
            {
                return false;
            }

            int partStart = 0;
            for (int i = 0; i <= id.Length; i++)
            {
                if (i == id.Length || id[i] == '/')
                {
                    int length = i - partStart;
                    if (length == 0)
                    {
                        return false;
                    }

                    if ((length == 1 && id[partStart] == '.') || (length == 2 && id[partStart] == '.' && id[partStart + 1] == '.'))
                    {
                        return false;
                    }

                    partStart = i + 1;
                    continue;
                }

                char c = id[i];
                bool ok = (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '-' || c == '_' || c == '.';
                if (!ok)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>True for a parameter name of ASCII letters, digits, '-' and '_' (1 … 64 characters).</summary>
        public static bool IsValidParameterKey(string key)
        {
            if (string.IsNullOrEmpty(key) || key.Length > 64)
            {
                return false;
            }

            for (int i = 0; i < key.Length; i++)
            {
                char c = key[i];
                bool ok = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '-' || c == '_';
                if (!ok)
                {
                    return false;
                }
            }

            return true;
        }

        /// <inheritdoc />
        public bool Equals(ScriptRef other)
        {
            if (!string.Equals(Script, other.Script, StringComparison.Ordinal))
            {
                return false;
            }

            IReadOnlyList<KeyValuePair<string, ScriptParameter>> mine = Parameters;
            IReadOnlyList<KeyValuePair<string, ScriptParameter>> theirs = other.Parameters;
            if (mine.Count != theirs.Count)
            {
                return false;
            }

            for (int i = 0; i < mine.Count; i++)
            {
                if (!string.Equals(mine[i].Key, theirs[i].Key, StringComparison.Ordinal) || !mine[i].Value.Equals(theirs[i].Value))
                {
                    return false;
                }
            }

            return true;
        }

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is ScriptRef other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => Script == null ? 0 : StringComparer.Ordinal.GetHashCode(Script) ^ Parameters.Count;

        /// <summary>Same script and parameters.</summary>
        public static bool operator ==(ScriptRef a, ScriptRef b) => a.Equals(b);

        /// <summary>Different script or parameters.</summary>
        public static bool operator !=(ScriptRef a, ScriptRef b) => !a.Equals(b);

        /// <summary>"script(k=v, …)" or "None" (allocates).</summary>
        public override string ToString()
        {
            if (IsNone)
            {
                return "None";
            }

            if (Parameters.Count == 0)
            {
                return Script;
            }

            var text = new System.Text.StringBuilder(Script).Append('(');
            for (int i = 0; i < Parameters.Count; i++)
            {
                if (i > 0)
                {
                    text.Append(", ");
                }

                text.Append(Parameters[i].Key).Append('=').Append(Parameters[i].Value.ToString());
            }

            return text.Append(')').ToString();
        }
    }
}
