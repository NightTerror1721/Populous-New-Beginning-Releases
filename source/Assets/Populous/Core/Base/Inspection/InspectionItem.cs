namespace Populous.Core.Inspection
{
    /// <summary>
    /// One element of an <see cref="InspectionSheet"/> (plain data; see <see cref="InspectionItemKind"/> for how each kind
    /// reads its fields). Filled by the sheet's helpers.
    /// </summary>
    public struct InspectionItem
    {
        /// <summary>What the item is.</summary>
        public InspectionItemKind Kind;

        /// <summary>Its colour.</summary>
        public InspectionTone Tone;

        /// <summary>True when the item is the picked one (choices, parameters).</summary>
        public bool Selected;

        /// <summary>Main text key (label, title or sentence template).</summary>
        public string Key;

        /// <summary>Second text key (body or small line template).</summary>
        public string Detail;

        /// <summary>Literal text (a label without a key, a parameter id).</summary>
        public string Text;

        /// <summary>Values (cells, template arguments).</summary>
        public InspectionValue V0;

        /// <summary>Second value.</summary>
        public InspectionValue V1;

        /// <summary>Third value.</summary>
        public InspectionValue V2;

        /// <summary>Fourth value.</summary>
        public InspectionValue V3;

        /// <summary>Fifth value.</summary>
        public InspectionValue V4;

        /// <summary>Action sent to the source when the item is used (0: none).</summary>
        public int Action;

        /// <summary>Argument of <see cref="Action"/>.</summary>
        public int Arg;

        /// <summary>First link of the item in the sheet.</summary>
        public int LinkStart;

        /// <summary>Number of links.</summary>
        public int LinkCount;

        /// <summary>Number of values the items hold.</summary>
        public const int ValueCount = 5;

        /// <summary>Value <paramref name="index"/> (0 … 4; others give none).</summary>
        public readonly InspectionValue Value(int index)
        {
            switch (index)
            {
                case 0: return V0;
                case 1: return V1;
                case 2: return V2;
                case 3: return V3;
                case 4: return V4;
                default: return InspectionValue.None;
            }
        }
    }
}
