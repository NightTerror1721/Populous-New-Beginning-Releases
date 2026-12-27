using System;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// The string ids of definitions ("brave", "hut", "blast"): lower-case letters, digits and '-', 1 … 64 characters.
    /// They are open (content adds new ones) and stable (levels and saves refer to them), so they are checked once,
    /// when content is built or loaded.
    /// </summary>
    public static class DefinitionId
    {
        /// <summary>Longest id.</summary>
        public const int MaxLength = 64;

        /// <summary>True when <paramref name="id"/> is a valid definition id.</summary>
        public static bool IsValid(string id)
        {
            if (string.IsNullOrEmpty(id) || id.Length > MaxLength || id[0] == '-' || id[id.Length - 1] == '-')
            {
                return false;
            }

            for (int i = 0; i < id.Length; i++)
            {
                char c = id[i];
                if (!((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '-'))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Returns <paramref name="id"/>, or throws when it is not valid.</summary>
        /// <exception cref="ArgumentException">Not a valid id; the message names <paramref name="what"/>.</exception>
        public static string Require(string id, string what)
        {
            if (!IsValid(id))
            {
                throw new ArgumentException("invalid " + what + " id \"" + id + "\" (lower-case letters, digits and '-')");
            }

            return id;
        }

        /// <summary>Throws when <paramref name="value"/> is negative.</summary>
        /// <exception cref="ArgumentException">Negative value.</exception>
        internal static int NotNegative(int value, string id, string field)
        {
            if (value < 0)
            {
                throw new ArgumentException(id + ": " + field + " must be 0 or more, got " + value);
            }

            return value;
        }
    }
}
