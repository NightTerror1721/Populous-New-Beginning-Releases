using System;
using System.Collections.Generic;
using BinJson2;

namespace Populous.Data.Content
{
    /// <summary>
    /// Readers of BinJson2 DOM fields that fail with a <see cref="ContentFormatException"/> naming the full path of
    /// the field (<c>placements[3].x</c>). Numbers must be integers: a fractional value is a format error, because
    /// layers 0-3 never use floating point.
    /// </summary>
    public static class DomFields
    {
        /// <summary>Path of a field of the object at <paramref name="parent"/>.</summary>
        public static string Path(string parent, string key) => string.IsNullOrEmpty(parent) ? key : parent + "." + key;

        /// <summary>Path of an element of the array at <paramref name="parent"/>.</summary>
        public static string Index(string parent, int index) => parent + "[" + index + "]";

        /// <summary>A required field of any type.</summary>
        public static BJValue Required(BJObject obj, string key, string path)
        {
            if (!obj.TryGetValue(key, out BJValue value) || value.IsNull)
            {
                throw new ContentFormatException(Path(path, key), "required field is missing");
            }

            return value;
        }

        /// <summary>A required text field.</summary>
        public static string RequiredString(BJObject obj, string key, string path) =>
            AsString(Required(obj, key, path), Path(path, key));

        /// <summary>An optional text field, <paramref name="fallback"/> when absent.</summary>
        public static string OptionalString(BJObject obj, string key, string path, string fallback) =>
            obj.TryGetValue(key, out BJValue value) && !value.IsNull ? AsString(value, Path(path, key)) : fallback;

        /// <summary>A required 32-bit integer field.</summary>
        public static int RequiredInt(BJObject obj, string key, string path) =>
            AsInt(Required(obj, key, path), Path(path, key));

        /// <summary>A required integer field within <paramref name="min"/> … <paramref name="max"/>.</summary>
        public static int RequiredInt(BJObject obj, string key, string path, int min, int max) =>
            InRange(RequiredInt(obj, key, path), min, max, Path(path, key));

        /// <summary>An optional integer field, <paramref name="fallback"/> when absent.</summary>
        public static int OptionalInt(BJObject obj, string key, string path, int fallback) =>
            obj.TryGetValue(key, out BJValue value) && !value.IsNull ? AsInt(value, Path(path, key)) : fallback;

        /// <summary>An optional integer field within <paramref name="min"/> … <paramref name="max"/>.</summary>
        public static int OptionalInt(BJObject obj, string key, string path, int fallback, int min, int max) =>
            obj.TryGetValue(key, out BJValue value) && !value.IsNull
                ? InRange(AsInt(value, Path(path, key)), min, max, Path(path, key))
                : fallback;

        /// <summary>A required 64-bit integer field.</summary>
        public static long RequiredLong(BJObject obj, string key, string path) =>
            AsLong(Required(obj, key, path), Path(path, key));

        /// <summary>A required array field.</summary>
        public static BJArray RequiredArray(BJObject obj, string key, string path)
        {
            BJValue value = Required(obj, key, path);
            if (!value.IsArray)
            {
                throw new ContentFormatException(Path(path, key), "expected an array");
            }

            return value.AsArray();
        }

        /// <summary>An optional array field, null when absent.</summary>
        public static BJArray OptionalArray(BJObject obj, string key, string path)
        {
            if (!obj.TryGetValue(key, out BJValue value) || value.IsNull)
            {
                return null;
            }

            if (!value.IsArray)
            {
                throw new ContentFormatException(Path(path, key), "expected an array");
            }

            return value.AsArray();
        }

        /// <summary>A required object field.</summary>
        public static BJObject RequiredObject(BJObject obj, string key, string path) =>
            AsObject(Required(obj, key, path), Path(path, key));

        /// <summary>An optional object field, null when absent.</summary>
        public static BJObject OptionalObject(BJObject obj, string key, string path) =>
            obj.TryGetValue(key, out BJValue value) && !value.IsNull ? AsObject(value, Path(path, key)) : null;

        /// <summary>The value as text.</summary>
        public static string AsString(in BJValue value, string path)
        {
            if (!value.IsString)
            {
                throw new ContentFormatException(path, "expected a text");
            }

            return value.AsString();
        }

        /// <summary>The value as a 32-bit integer.</summary>
        public static int AsInt(in BJValue value, string path)
        {
            long number = AsLong(value, path);
            if (number < int.MinValue || number > int.MaxValue)
            {
                throw new ContentFormatException(path, "integer " + number + " does not fit in 32 bits");
            }

            return (int)number;
        }

        /// <summary>The value as a 64-bit integer (fractional numbers are rejected).</summary>
        public static long AsLong(in BJValue value, string path)
        {
            if (!value.IsInteger || !value.TryGetInt64(out long number))
            {
                throw new ContentFormatException(path, value.IsNumber ? "expected an integer, got a fractional number" : "expected an integer");
            }

            return number;
        }

        /// <summary>An optional true/false field, <paramref name="fallback"/> when absent.</summary>
        public static bool OptionalBool(BJObject obj, string key, string path, bool fallback) =>
            obj.TryGetValue(key, out BJValue value) && !value.IsNull ? AsBool(value, Path(path, key)) : fallback;

        /// <summary>The value as true or false.</summary>
        public static bool AsBool(in BJValue value, string path)
        {
            if (!value.IsBool || !value.TryGetBool(out bool result))
            {
                throw new ContentFormatException(path, "expected true or false");
            }

            return result;
        }

        /// <summary>The value as an object.</summary>
        public static BJObject AsObject(in BJValue value, string path)
        {
            if (!value.IsObject)
            {
                throw new ContentFormatException(path, "expected an object");
            }

            return value.AsObject();
        }

        /// <summary>The value as an array.</summary>
        public static BJArray AsArray(in BJValue value, string path)
        {
            if (!value.IsArray)
            {
                throw new ContentFormatException(path, "expected an array");
            }

            return value.AsArray();
        }

        /// <summary>Checks a range.</summary>
        public static int InRange(int value, int min, int max, string path)
        {
            if (value < min || value > max)
            {
                throw new ContentFormatException(path, "value " + value + " is outside " + min + " … " + max);
            }

            return value;
        }

        /// <summary>
        /// For <see cref="ContentTrust.Untrusted"/> files, rejects any key of <paramref name="obj"/> that is not in
        /// <paramref name="known"/>; for official files unknown keys are ignored, so a newer build can add fields
        /// without breaking older readers of our own content.
        /// </summary>
        public static void CheckKeys(BJObject obj, string path, ContentTrust trust, IReadOnlyCollection<string> known)
        {
            if (trust != ContentTrust.Untrusted)
            {
                return;
            }

            for (int i = 0; i < obj.Count; i++)
            {
                string key = obj.KeyAt(i);
                if (!Contains(known, key))
                {
                    throw new ContentFormatException(Path(path, key), "unknown field");
                }
            }
        }

        private static bool Contains(IReadOnlyCollection<string> known, string key)
        {
            foreach (string candidate in known)
            {
                if (string.Equals(candidate, key, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
