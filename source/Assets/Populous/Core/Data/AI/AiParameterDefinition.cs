using System;

namespace Populous.Data.AI
{
    /// <summary>One AI parameter of <c>Content/AI/parameters.json</c>: id, type, default and range (plan F15.2).</summary>
    public sealed class AiParameterDefinition
    {
        /// <summary>Creates a definition; <paramref name="defaultValue"/> must lie in [<paramref name="min"/>, <paramref name="max"/>].</summary>
        public AiParameterDefinition(string id, AiParameterType type, int defaultValue, int min, int max, string doc = null)
        {
            if (string.IsNullOrEmpty(id))
            {
                throw new ArgumentException("a parameter needs an id", nameof(id));
            }

            if (type == AiParameterType.Bool)
            {
                min = 0;
                max = 1;
            }

            if (min > max || defaultValue < min || defaultValue > max)
            {
                throw new ArgumentOutOfRangeException(nameof(defaultValue), defaultValue,
                    id + ": the default must lie in [" + min + ", " + max + "]");
            }

            Id = id;
            Type = type;
            Default = defaultValue;
            Min = min;
            Max = max;
            Doc = doc ?? string.Empty;
        }

        /// <summary>Stable id (camelCase, the name Lua and the design use).</summary>
        public string Id { get; }

        /// <summary>Meaning of the value.</summary>
        public AiParameterType Type { get; }

        /// <summary>Value before any character, skill, level or script changes it.</summary>
        public int Default { get; }

        /// <summary>Lowest value; anything lower is clamped.</summary>
        public int Min { get; }

        /// <summary>Highest value; anything higher is clamped.</summary>
        public int Max { get; }

        /// <summary>One line for the console and the generated docs.</summary>
        public string Doc { get; }

        /// <summary><paramref name="value"/> inside the range.</summary>
        public int Clamp(int value) => value < Min ? Min : value > Max ? Max : value;
    }
}
