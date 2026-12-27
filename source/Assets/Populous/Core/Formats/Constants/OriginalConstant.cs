namespace Populous.Formats.Constants
{
    /// <summary>One <c>P3CONST_NAME = value</c> entry of <c>constant.dat</c>, as written in the file.</summary>
    public readonly struct OriginalConstant
    {
        /// <summary>An entry.</summary>
        public OriginalConstant(string name, int value, int line)
        {
            Name = name;
            Value = value;
            Line = line;
        }

        /// <summary>Name without the <c>P3CONST_</c> prefix, spelled as in the file (including <c>SHAMEN</c>, <c>%</c>, <c>+</c>).</summary>
        public string Name { get; }

        /// <summary>The integer exactly as written (percentages are still whole percent here).</summary>
        public int Value { get; }

        /// <summary>1-based line in the decoded text, for messages.</summary>
        public int Line { get; }

        /// <summary>"NAME = value" (allocates).</summary>
        public override string ToString() => Name + " = " + Value;
    }
}
