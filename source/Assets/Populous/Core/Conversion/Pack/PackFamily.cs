using System;

namespace Populous.Conversion.Pack
{
    /// <summary>A family of the manifest: its file and the file's hash.</summary>
    public sealed class PackFamily
    {
        /// <summary>A family.</summary>
        public PackFamily(string id, string file, string hash)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            File = file ?? throw new ArgumentNullException(nameof(file));
            Hash = hash ?? throw new ArgumentNullException(nameof(hash));
        }

        /// <summary>The step that makes it.</summary>
        public string Id { get; }

        /// <summary>Its file, in the pack's folder.</summary>
        public string File { get; }

        /// <summary>xxHash64 of the file, 16 hexadecimal digits.</summary>
        public string Hash { get; }
    }
}
