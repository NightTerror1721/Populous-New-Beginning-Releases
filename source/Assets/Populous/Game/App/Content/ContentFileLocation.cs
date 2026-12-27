using System;
using System.IO;
using Populous.Data.Content;

namespace Populous.App.Content
{
    /// <summary>A content file found by <see cref="ContentFile.Resolve"/>.</summary>
    public readonly struct ContentFileLocation
    {
        public ContentFileLocation(ContentFileKind kind, string path)
        {
            Kind = kind;
            Path = path;
        }

        /// <summary>Which of the two files exists.</summary>
        public ContentFileKind Kind { get; }

        /// <summary>Absolute path of that file; the <c>.json</c> path that was looked for when nothing was found.</summary>
        public string Path { get; }

        /// <summary>True when a file was found.</summary>
        public bool Exists => Kind != ContentFileKind.NotFound;
    }
}
