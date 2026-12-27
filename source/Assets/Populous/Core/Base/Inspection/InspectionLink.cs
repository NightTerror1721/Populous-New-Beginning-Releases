namespace Populous.Core.Inspection
{
    /// <summary>A link chip under an item (a parameter behind an explanation): label, value, and what clicking it does.</summary>
    public readonly struct InspectionLink
    {
        /// <summary>A link labelled <paramref name="key"/> showing <paramref name="value"/>.</summary>
        public InspectionLink(string key, InspectionValue value, int action, int arg)
        {
            Key = key;
            Value = value;
            Action = action;
            Arg = arg;
        }

        /// <summary>Label text key.</summary>
        public string Key { get; }

        /// <summary>Value shown after the label (none: label only).</summary>
        public InspectionValue Value { get; }

        /// <summary>Action sent to the source when clicked.</summary>
        public int Action { get; }

        /// <summary>Argument of <see cref="Action"/>.</summary>
        public int Arg { get; }
    }
}
