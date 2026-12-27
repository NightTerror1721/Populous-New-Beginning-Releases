using Populous.Formats.Constants;

namespace Populous.Formats.Import
{
    /// <summary>
    /// One row of the "constant → field" table: the name the original reads (without <c>P3CONST_</c>), the unit the field
    /// expects, and the original's compiled default, used when <c>constant.dat</c> does not set the name. Percent defaults are
    /// given in whole percent, as the file writes them.
    /// </summary>
    internal readonly struct ConstantField
    {
        public ConstantField(string name, ConstantUnit unit, int exeDefault)
        {
            Name = name;
            Unit = unit;
            ExeDefault = exeDefault;
        }

        public string Name { get; }

        public ConstantUnit Unit { get; }

        public int ExeDefault { get; }

        /// <summary>True for the empty row: the field has no constant and is 0.</summary>
        public bool IsNone => Name == null;
    }
}
