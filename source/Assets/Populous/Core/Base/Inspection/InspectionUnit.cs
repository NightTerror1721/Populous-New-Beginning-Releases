namespace Populous.Core.Inspection
{
    /// <summary>What an <see cref="InspectionValue"/> holds and how the view writes it.</summary>
    public enum InspectionUnit : byte
    {
        /// <summary>No value: nothing is written.</summary>
        None = 0,

        /// <summary>A whole number.</summary>
        Count = 1,

        /// <summary>A percentage (the number, then " %").</summary>
        Percent = 2,

        /// <summary>A distance in map cells.</summary>
        Cells = 3,

        /// <summary>A time in simulation ticks, written as seconds or minutes with <see cref="InspectionSheet.TicksPerSecond"/>.</summary>
        Ticks = 4,

        /// <summary>A number of AI turns.</summary>
        Turns = 5,

        /// <summary>On (non-zero) or off.</summary>
        Flag = 6,

        /// <summary>A tribe: its raw id 0-8 in <see cref="InspectionValue.Number"/>.</summary>
        Tribe = 7,

        /// <summary>A text key, translated by the view (<see cref="InspectionValue.Text"/>).</summary>
        Key = 8,

        /// <summary>Text shown as it is (an id, a name from the content).</summary>
        Literal = 9,

        /// <summary>A match time in ticks since the start, written as minutes:seconds.</summary>
        Clock = 10,
    }
}
