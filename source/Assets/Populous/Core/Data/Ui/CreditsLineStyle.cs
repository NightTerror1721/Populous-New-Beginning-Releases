namespace Populous.Data.Ui
{
    /// <summary>How a line of the credits is drawn (<c>Content/Ui/credits.json</c>).</summary>
    public enum CreditsLineStyle : byte
    {
        /// <summary>A game's name, large (our own block and the original's).</summary>
        Heading = 0,

        /// <summary>A line under a heading (studio, year).</summary>
        Subheading = 1,

        /// <summary>A section's title (the original: a role with no names, "Production", "Design"…).</summary>
        Section = 2,

        /// <summary>A role over its names (the original: the number of a credits.txt block).</summary>
        Role = 3,

        /// <summary>A name (the original: each text line).</summary>
        Name = 4,

        /// <summary>Empty lines (the original: a line of spaces), <see cref="CreditsLine.Count"/> of them.</summary>
        Blank = 5,
    }
}
