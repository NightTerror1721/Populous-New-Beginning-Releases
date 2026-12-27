using System.IO;

namespace Populous.Conversion
{
    /// <summary>Common ways to read an <see cref="IOriginalFiles"/>.</summary>
    public static class OriginalFilesExtensions
    {
        /// <summary>The bytes of a file, or null when it is not there.</summary>
        public static byte[] ReadOrNull(this IOriginalFiles files, string path) => files.Exists(path) ? files.Read(path) : null;

        /// <summary>A text file (UTF-8 unless its first bytes say otherwise).</summary>
        /// <exception cref="OriginalFileMissingException">It is not there.</exception>
        public static string ReadText(this IOriginalFiles files, string path)
        {
            using (var reader = new StreamReader(new MemoryStream(files.Read(path))))
            {
                return reader.ReadToEnd();
            }
        }
    }
}
