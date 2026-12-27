using System;

namespace Populous.App.Matches
{
    /// <summary>
    /// One part of the future match save (plan F13.11.7a): the save writes each part's bytes under its <see cref="PartId"/>
    /// and hands them back on load. Parts are player data: <see cref="Load"/> reads them as untrusted.
    /// </summary>
    public interface IMatchSavePart
    {
        /// <summary>Stable name of the part in the save file.</summary>
        string PartId { get; }

        /// <summary>The part's state now.</summary>
        byte[] Save();

        /// <summary>Restores a state written by <see cref="Save"/> (throws on a broken one, leaving the part as it was).</summary>
        void Load(ReadOnlySpan<byte> data);
    }
}
