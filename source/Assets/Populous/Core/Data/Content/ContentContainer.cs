using System;
using BinJson2;

namespace Populous.Data.Content
{
    /// <summary>
    /// The binary encoding of our content (<c>.bjson</c>): a BinJson2 container with a FourCC kind (what the file is),
    /// the content version, an xxHash64 of the body and Deflate when it pays (<see cref="BJCompression.Auto"/>).
    /// The output is deterministic: the same document gives the same bytes.
    /// </summary>
    public static class ContentContainer
    {
        /// <summary>Encodes a document.</summary>
        public static byte[] Encode(in BJValue root, BJFourCC kind, int contentVersion)
        {
            if (contentVersion < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(contentVersion));
            }

            return BJContainer.Encode(root, new BJEncodeOptions(kind, (uint)contentVersion));
        }

        /// <summary>Decodes a document of the expected kind and returns its root object.</summary>
        /// <exception cref="ContentFormatException">Wrong kind, corrupted, over the limits of <paramref name="trust"/>, or not an object.</exception>
        public static BJObject Decode(ReadOnlySpan<byte> file, BJFourCC expectedKind, ContentTrust trust)
        {
            try
            {
                using (BJDocument document = BJContainer.Decode(file, ContentLimits.For(trust), null, expectedKind))
                {
                    BJValue root = document.ReadRoot();
                    if (!root.IsObject)
                    {
                        throw new ContentFormatException(string.Empty, "the document root must be an object");
                    }

                    return root.AsObject();
                }
            }
            catch (BJFormatException e)
            {
                throw new ContentFormatException(string.Empty, "invalid " + expectedKind + " file: " + e.Message, e);
            }
        }
    }
}
