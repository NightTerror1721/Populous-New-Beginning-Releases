namespace Populous.Conversion.Pack
{
    /// <summary>What an entry of a family file holds. The values are written in the pack: never renumber them.</summary>
    public enum PackEntryKind
    {
        /// <summary>Bytes of a format the reader of the key knows.</summary>
        Data = 0,

        /// <summary>A picture.</summary>
        Image = 1,

        /// <summary>A mesh.</summary>
        Mesh = 2,

        /// <summary>A sound.</summary>
        Sound = 3,
    }
}
