using System;

namespace Populous.Data.Scripts
{
    /// <summary>
    /// One parameter value of a <see cref="ScriptRef"/>: a 64-bit integer or a text. There are no fractional values,
    /// because layers 0-3 never use floating point; a script that needs a fraction takes an integer in its own unit.
    /// </summary>
    public readonly struct ScriptParameter : IEquatable<ScriptParameter>
    {
        private readonly long _int;
        private readonly string _text;

        private ScriptParameter(long value, string text)
        {
            _int = value;
            _text = text;
        }

        /// <summary>An integer parameter.</summary>
        public static ScriptParameter FromInt(long value) => new ScriptParameter(value, null);

        /// <summary>A text parameter.</summary>
        /// <exception cref="ArgumentNullException">The text is null.</exception>
        public static ScriptParameter FromText(string text) =>
            new ScriptParameter(0, text ?? throw new ArgumentNullException(nameof(text)));

        /// <summary>True for an integer, false for a text.</summary>
        public bool IsInt => _text == null;

        /// <summary>The integer (0 for a text).</summary>
        public long Int => _int;

        /// <summary>The text (null for an integer).</summary>
        public string Text => _text;

        /// <inheritdoc />
        public bool Equals(ScriptParameter other) => _int == other._int && string.Equals(_text, other._text, StringComparison.Ordinal);

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is ScriptParameter other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => IsInt ? _int.GetHashCode() : StringComparer.Ordinal.GetHashCode(_text);

        /// <summary>The integer or the quoted text (allocates).</summary>
        public override string ToString() => IsInt ? _int.ToString(System.Globalization.CultureInfo.InvariantCulture) : "\"" + _text + "\"";
    }
}
