namespace Populous.Data.AI
{
    /// <summary>One parameter an opening step sets while it runs (<c>set[]</c>: <c>{ "id", "value" }</c>).</summary>
    public readonly struct AiOpeningSetting
    {
        /// <summary>A setting of parameter <paramref name="id"/> to <paramref name="value"/>.</summary>
        public AiOpeningSetting(string id, int value)
        {
            Id = id ?? string.Empty;
            Value = value;
        }

        /// <summary>Parameter id (<c>parameters.json</c>).</summary>
        public string Id { get; }

        /// <summary>Value while the step runs.</summary>
        public int Value { get; }
    }
}
