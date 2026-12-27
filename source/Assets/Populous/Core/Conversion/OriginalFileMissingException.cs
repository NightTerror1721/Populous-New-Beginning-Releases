using System.IO;

namespace Populous.Conversion
{
    /// <summary>A file of the original game that a converter needs is not in the copy.</summary>
    public sealed class OriginalFileMissingException : FileNotFoundException
    {
        /// <summary>For the relative path <paramref name="path"/>.</summary>
        public OriginalFileMissingException(string path)
            : base("the original's file " + path + " is missing", path)
        {
        }
    }
}
