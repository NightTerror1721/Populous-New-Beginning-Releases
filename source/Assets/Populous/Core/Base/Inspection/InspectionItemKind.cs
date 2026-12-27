namespace Populous.Core.Inspection
{
    /// <summary>
    /// What an <see cref="InspectionItem"/> is, and so how its fields are read. Templates (<see cref="InspectionItem.Key"/>,
    /// <see cref="InspectionItem.Detail"/>) are text keys whose <c>{0}</c> … <c>{4}</c> are the item's values V0 … V4.
    /// </summary>
    public enum InspectionItemKind : byte
    {
        /// <summary>Starts a card (a framed group) titled by Key; it runs to the next card or group.</summary>
        Card = 0,

        /// <summary>A heading without a frame (Key); ends the current card.</summary>
        Group = 1,

        /// <summary>A key figure: label Key, big value V0, small line Detail (args V1, V2).</summary>
        Metric = 2,

        /// <summary>A label (Key, or Text when Key is null) and a value V0.</summary>
        Row = 3,

        /// <summary>A bar: label Key, value V0 out of V1, optional marker V2 (same unit), coloured by the tone.</summary>
        Meter = 4,

        /// <summary>An explanation: title Key, body Detail (args V0 … V4), coloured by the tone, with links.</summary>
        Note = 5,

        /// <summary>Table header: V0 … V4 are column title keys (<see cref="InspectionUnit.Key"/>).</summary>
        Columns = 6,

        /// <summary>Table row: V0 … V4 are its cells.</summary>
        Cells = 7,

        /// <summary>A pill the user picks: label Key, or V0 when Key is null; V1 a badge; Selected; Action and Arg.</summary>
        Choice = 8,

        /// <summary>A button: label Key; Action and Arg.</summary>
        Button = 9,

        /// <summary>An edit box holding V0; submitting sends Action and Arg with the typed text.</summary>
        Input = 10,

        /// <summary>A parameter row: name Key, id Text, value V0, source V1 (a key); Selected; Action and Arg pick it.</summary>
        Parameter = 11,

        /// <summary>A log line: time V0, source V1 (a key), sentence Key (args V0 … V4); coloured by the tone.</summary>
        Log = 12,

        /// <summary>A paragraph: Key (args V0 … V4), or Text when Key is null.</summary>
        Text = 13,
    }
}
