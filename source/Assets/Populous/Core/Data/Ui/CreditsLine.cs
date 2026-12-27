namespace Populous.Data.Ui
{
    /// <summary>One line of the credits: a style and its text (a text key or literal text), or empty lines.</summary>
    public readonly struct CreditsLine
    {
        /// <summary>A line of <paramref name="style"/> with text key <paramref name="key"/> or literal <paramref name="text"/>.</summary>
        public CreditsLine(CreditsLineStyle style, string key, string text, int count = 1)
        {
            Style = style;
            Key = key;
            Text = text;
            Count = count;
        }

        /// <summary>How it is drawn.</summary>
        public CreditsLineStyle Style { get; }

        /// <summary>Text key (a role's original text, <c>orig.1072</c>), or null.</summary>
        public string Key { get; }

        /// <summary>Literal text (a name), or null.</summary>
        public string Text { get; }

        /// <summary>Empty lines of a <see cref="CreditsLineStyle.Blank"/> line (1 or more).</summary>
        public int Count { get; }
    }
}
