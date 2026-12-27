using BinJson2;

namespace Populous.Data.Content
{
    /// <summary>
    /// The header every content document starts with: <c>"format"</c> (what the file is, e.g. <c>"populous.level"</c>)
    /// and <c>"version"</c> (the layout version of that format, from 1).
    /// </summary>
    public static class ContentDocument
    {
        /// <summary>Key of the format name.</summary>
        public const string FormatKey = "format";

        /// <summary>Key of the version.</summary>
        public const string VersionKey = "version";

        /// <summary>A new root object holding the header.</summary>
        public static BJObject NewRoot(string format, int version)
        {
            var root = new BJObject();
            root.Add(FormatKey, format);
            root.Add(VersionKey, version);
            return root;
        }

        /// <summary>Checks the header and returns the version.</summary>
        /// <exception cref="ContentFormatException">Another format, or a version outside 1 … <paramref name="maxVersion"/>.</exception>
        public static int ReadVersion(BJObject root, string expectedFormat, int maxVersion)
        {
            string format = DomFields.RequiredString(root, FormatKey, string.Empty);
            if (format != expectedFormat)
            {
                throw new ContentFormatException(FormatKey, "expected a \"" + expectedFormat + "\" document, got \"" + format + "\"");
            }

            int version = DomFields.RequiredInt(root, VersionKey, string.Empty);
            if (version < 1 || version > maxVersion)
            {
                throw new ContentFormatException(VersionKey, "version " + version + " of " + expectedFormat
                    + " is not supported (this build reads 1 … " + maxVersion + ")");
            }

            return version;
        }
    }
}
