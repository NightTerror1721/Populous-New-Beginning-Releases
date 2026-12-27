using System;

namespace Populous.Data.Content
{
    /// <summary>
    /// A content file (level, definitions…) is not valid. <see cref="Path"/> locates the field in the document, in the
    /// form <c>tribes[1].scripts[0].id</c>, so the error can be found in the JSON directly.
    /// </summary>
    public sealed class ContentFormatException : Exception
    {
        /// <summary>Creates the exception; the message shown is "path: message".</summary>
        public ContentFormatException(string path, string message)
            : base((string.IsNullOrEmpty(path) ? "(root)" : path) + ": " + message)
        {
            Path = path ?? string.Empty;
        }

        /// <summary>Creates the exception wrapping a lower-level error.</summary>
        public ContentFormatException(string path, string message, Exception inner)
            : base((string.IsNullOrEmpty(path) ? "(root)" : path) + ": " + message, inner)
        {
            Path = path ?? string.Empty;
        }

        /// <summary>Path of the field in the document ("" = the root).</summary>
        public string Path { get; }
    }
}
