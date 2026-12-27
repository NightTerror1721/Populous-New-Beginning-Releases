using System;

namespace Populous.Formats.Binary
{
    /// <summary>
    /// An original file does not have the expected shape. Carries the name of the file and the absolute byte offset
    /// where the problem was found, so a broken or unexpected file can be located with a hex viewer.
    /// </summary>
    public sealed class OriginalFormatException : Exception
    {
        /// <summary>Creates the exception; the message shown is "source @ offset: message".</summary>
        public OriginalFormatException(string sourceName, int offset, string message)
            : base((sourceName ?? "?") + " @ " + offset + ": " + message)
        {
            SourceName = sourceName ?? "?";
            Offset = offset;
        }

        /// <summary>Name of the file (or test buffer) being read.</summary>
        public string SourceName { get; }

        /// <summary>Absolute byte offset of the problem.</summary>
        public int Offset { get; }
    }
}
