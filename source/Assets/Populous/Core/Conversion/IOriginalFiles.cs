using System.Collections.Generic;

namespace Populous.Conversion
{
    /// <summary>
    /// The files of a copy of the original game, read only. Paths are relative to its root with <c>/</c>
    /// (<c>data/HSPR0-0.DAT</c>) and ignore letter case: the installs mix <c>pal0-c.dat</c> and <c>BL320-C.DAT</c>.
    /// </summary>
    public interface IOriginalFiles
    {
        /// <summary>True when the file is there.</summary>
        bool Exists(string path);

        /// <summary>The bytes of a file.</summary>
        /// <exception cref="OriginalFileMissingException">It is not there.</exception>
        byte[] Read(string path);

        /// <summary>Relative paths of the files right inside a folder, as spelled on disk, sorted; empty when it is not there.</summary>
        IReadOnlyList<string> List(string folder);
    }
}
