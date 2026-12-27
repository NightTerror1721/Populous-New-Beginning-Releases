namespace Populous.Core.Inspection
{
    /// <summary>
    /// One value of an inspection item: a number with its unit, or a text (a key to translate or literal text). Plain data;
    /// building one never allocates (texts are references to strings that already exist).
    /// </summary>
    public readonly struct InspectionValue
    {
        /// <summary>A value of <paramref name="unit"/>.</summary>
        public InspectionValue(InspectionUnit unit, long number, string text)
        {
            Unit = unit;
            Number = number;
            Text = text;
        }

        /// <summary>The unit; <see cref="InspectionUnit.None"/> for no value.</summary>
        public InspectionUnit Unit { get; }

        /// <summary>The number (every unit except <see cref="InspectionUnit.Key"/> and <see cref="InspectionUnit.Literal"/>).</summary>
        public long Number { get; }

        /// <summary>The text key or literal text.</summary>
        public string Text { get; }

        /// <summary>True when there is no value.</summary>
        public bool IsNone => Unit == InspectionUnit.None;

        /// <summary>No value.</summary>
        public static InspectionValue None => default;

        /// <summary>A whole number.</summary>
        public static InspectionValue Count(long value) => new InspectionValue(InspectionUnit.Count, value, null);

        /// <summary>A percentage.</summary>
        public static InspectionValue Percent(long value) => new InspectionValue(InspectionUnit.Percent, value, null);

        /// <summary>A distance in cells.</summary>
        public static InspectionValue Cells(long value) => new InspectionValue(InspectionUnit.Cells, value, null);

        /// <summary>A time in ticks.</summary>
        public static InspectionValue Ticks(long value) => new InspectionValue(InspectionUnit.Ticks, value, null);

        /// <summary>A number of AI turns.</summary>
        public static InspectionValue Turns(long value) => new InspectionValue(InspectionUnit.Turns, value, null);

        /// <summary>On or off.</summary>
        public static InspectionValue Flag(bool on) => new InspectionValue(InspectionUnit.Flag, on ? 1 : 0, null);

        /// <summary>A tribe by its raw id.</summary>
        public static InspectionValue Tribe(int raw) => new InspectionValue(InspectionUnit.Tribe, raw, null);

        /// <summary>A text key; null gives no value.</summary>
        public static InspectionValue Key(string key) => key == null ? default : new InspectionValue(InspectionUnit.Key, 0, key);

        /// <summary>Literal text; null gives no value.</summary>
        public static InspectionValue Literal(string text) => text == null ? default : new InspectionValue(InspectionUnit.Literal, 0, text);

        /// <summary>A match time in ticks since the start.</summary>
        public static InspectionValue Clock(long tick) => new InspectionValue(InspectionUnit.Clock, tick, null);
    }
}
