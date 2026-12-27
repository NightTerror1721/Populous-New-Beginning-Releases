using System;
using System.IO;
using Populous.Data.Content;

namespace Populous.App.Content
{
    /// <summary>
    /// The one rule for reading content files: <c>&lt;name&gt;.bjson</c> when it exists, else <c>&lt;name&gt;.json</c>. The
    /// base game ships baked files; a mod can ship plain JSON without any tool. Errors name the file, and for JSON where in it
    /// the text is wrong.
    /// </summary>
    public static class ContentFile
    {
        /// <summary>Extension of a baked file.</summary>
        public const string BakedExtension = ".bjson";

        /// <summary>Extension of a JSON file.</summary>
        public const string JsonExtension = ".json";

        /// <summary>Finds <c>&lt;name&gt;.bjson</c> or <c>&lt;name&gt;.json</c> in <paramref name="folder"/>.</summary>
        public static ContentFileLocation Resolve(string folder, string name)
        {
            if (string.IsNullOrEmpty(folder))
            {
                throw new ArgumentException("no folder", nameof(folder));
            }

            if (string.IsNullOrEmpty(name) || name.IndexOfAny(new[] { '/', '\\' }) >= 0)
            {
                throw new ArgumentException("\"" + name + "\" is not a file name without folders", nameof(name));
            }

            string baked = Path.Combine(folder, name + BakedExtension);
            if (File.Exists(baked))
            {
                return new ContentFileLocation(ContentFileKind.Baked, baked);
            }

            string json = Path.Combine(folder, name + JsonExtension);
            return File.Exists(json)
                ? new ContentFileLocation(ContentFileKind.Json, json)
                : new ContentFileLocation(ContentFileKind.NotFound, json);
        }

        /// <summary>
        /// Reads <c>&lt;name&gt;</c> from <paramref name="folder"/> with the reader of its kind.
        /// </summary>
        /// <exception cref="FileNotFoundException">Neither file exists.</exception>
        /// <exception cref="ContentFormatException">Malformed; the message starts with the file name.</exception>
        public static T Read<T>(string folder, string name, ContentTrust trust,
            Func<byte[], ContentTrust, T> fromBaked, Func<string, ContentTrust, T> fromJson)
        {
            if (fromBaked == null)
            {
                throw new ArgumentNullException(nameof(fromBaked));
            }

            if (fromJson == null)
            {
                throw new ArgumentNullException(nameof(fromJson));
            }

            ContentFileLocation location = Resolve(folder, name);
            switch (location.Kind)
            {
                case ContentFileKind.Baked:
                    return Named(location.Path, () => fromBaked(File.ReadAllBytes(location.Path), trust));
                case ContentFileKind.Json:
                    return Named(location.Path, () => fromJson(File.ReadAllText(location.Path), trust));
                default:
                    throw new FileNotFoundException("neither " + name + BakedExtension + " nor " + name + JsonExtension
                        + " exists in " + folder, location.Path);
            }
        }

        private static T Named<T>(string path, Func<T> read)
        {
            try
            {
                return read();
            }
            catch (ContentFormatException e)
            {
                throw new ContentFormatException(e.Path, Path.GetFileName(path) + ": " + StripPath(e), e);
            }
        }

        // The inner message is "path: message"; the new exception adds its own path prefix.
        private static string StripPath(ContentFormatException e)
        {
            string prefix = (string.IsNullOrEmpty(e.Path) ? "(root)" : e.Path) + ": ";
            return e.Message.StartsWith(prefix, StringComparison.Ordinal) ? e.Message.Substring(prefix.Length) : e.Message;
        }
    }
}
