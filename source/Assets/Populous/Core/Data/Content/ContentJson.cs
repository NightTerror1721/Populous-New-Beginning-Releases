using BinJson2;

namespace Populous.Data.Content
{
    /// <summary>
    /// The text encoding of our content: the JSON we keep in the repository and review in pull requests.
    /// It is always written the same way (2-space indent, <c>\n</c> line ends, a final newline), so the same document
    /// gives the same text on Windows and Linux and a diff shows only what changed.
    /// </summary>
    public static class ContentJson
    {
        private static readonly BJJsonOptions WriteOptions = new BJJsonOptions(indent: 2);

        /// <summary>Writes <paramref name="root"/> as indented JSON.</summary>
        public static string Write(BJObject root) => BJJson.Serialize(root, WriteOptions) + "\n";

        /// <summary>Parses JSON text into its root object, within the limits of <paramref name="trust"/>.</summary>
        /// <exception cref="ContentFormatException">Not valid JSON, over the limits, or the root is not an object.</exception>
        public static BJObject Read(string json, ContentTrust trust)
        {
            if (json == null)
            {
                throw new ContentFormatException(string.Empty, "no JSON text");
            }

            BJValue root;
            try
            {
                root = BJJson.Parse(json, ContentLimits.For(trust));
            }
            catch (BJFormatException e)
            {
                throw new ContentFormatException(string.Empty, "invalid JSON: " + e.Message, e);
            }

            if (!root.IsObject)
            {
                throw new ContentFormatException(string.Empty, "the document root must be an object");
            }

            return root.AsObject();
        }
    }
}
