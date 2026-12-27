using System;

namespace Populous.Data.Spectator
{
    /// <summary>A per-definition value of the spectator catalog: a spell's points, a building's factor (‰).</summary>
    public sealed class InterestWeight
    {
        /// <summary>The value <paramref name="value"/> of definition <paramref name="id"/>.</summary>
        public InterestWeight(string id, int value)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            if (value < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(value));
            }

            Value = value;
        }

        /// <summary>Definition id (spell or building, as in <c>game.json</c>).</summary>
        public string Id { get; }

        /// <summary>The value.</summary>
        public int Value { get; }
    }
}
