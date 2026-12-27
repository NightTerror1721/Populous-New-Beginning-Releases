namespace Populous.Data.Worlds
{
    /// <summary>
    /// Rules of a world id (plan F3, Q16): "&lt;namespace&gt;/&lt;name&gt;", each part 1 … 48 characters of lower-case
    /// letters, digits and '-', not starting or ending with '-'. Examples: "original/frozen-peaks", "custom/my-world".
    /// The namespace says where the world comes from (original game, modern patch, a mod); a level names its world by
    /// this id, never by the original's landscape letter.
    /// </summary>
    public static class WorldIds
    {
        /// <summary>Most characters in the namespace or the name.</summary>
        public const int MaxPartLength = 48;

        /// <summary>Separator between the namespace and the name.</summary>
        public const char Separator = '/';

        /// <summary>True when <paramref name="id"/> follows the rules above.</summary>
        public static bool IsValid(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return false;
            }

            int slash = id.IndexOf(Separator);
            if (slash < 0 || id.IndexOf(Separator, slash + 1) >= 0)
            {
                return false;
            }

            return IsValidPart(id, 0, slash) && IsValidPart(id, slash + 1, id.Length - slash - 1);
        }

        /// <summary>The namespace of a valid id ("original" for "original/frozen-peaks").</summary>
        /// <exception cref="System.ArgumentException">Not a valid id.</exception>
        public static string NamespaceOf(string id)
        {
            Check(id);
            return id.Substring(0, id.IndexOf(Separator));
        }

        /// <summary>The name of a valid id ("frozen-peaks" for "original/frozen-peaks").</summary>
        /// <exception cref="System.ArgumentException">Not a valid id.</exception>
        public static string NameOf(string id)
        {
            Check(id);
            return id.Substring(id.IndexOf(Separator) + 1);
        }

        /// <summary>"&lt;ns&gt;/&lt;name&gt;", checked.</summary>
        /// <exception cref="System.ArgumentException">The result is not a valid id.</exception>
        public static string Make(string ns, string name)
        {
            string id = ns + Separator + name;
            Check(id);
            return id;
        }

        private static void Check(string id)
        {
            if (!IsValid(id))
            {
                throw new System.ArgumentException("invalid world id \"" + id + "\" (\"<namespace>/<name>\", lower-case letters, digits and '-')", nameof(id));
            }
        }

        private static bool IsValidPart(string id, int start, int length)
        {
            if (length < 1 || length > MaxPartLength || id[start] == '-' || id[start + length - 1] == '-')
            {
                return false;
            }

            for (int i = start; i < start + length; i++)
            {
                char c = id[i];
                if (!((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '-'))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
