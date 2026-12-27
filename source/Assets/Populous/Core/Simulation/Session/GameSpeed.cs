using System;

namespace Populous.Simulation.Session
{
    /// <summary>
    /// Game speed: how many ticks run per tick's worth of real time. 1 … 5 in normal play, up to 33 with the debug
    /// speeds (the original's speed level 0 … 4, 32 in debug, repeats the world update level + 1 times per turn).
    /// </summary>
    public readonly struct GameSpeed : IEquatable<GameSpeed>
    {
        /// <summary>Normal speed.</summary>
        public const int Normal = 1;

        /// <summary>Highest speed of normal play.</summary>
        public const int MaxNormal = 5;

        /// <summary>Highest debug speed.</summary>
        public const int MaxDebug = 33;

        // Stored minus one so default(GameSpeed) is normal speed.
        private readonly int _minusOne;

        /// <summary>A speed of <paramref name="multiplier"/> × normal.</summary>
        /// <exception cref="ArgumentOutOfRangeException">Not 1 … <see cref="MaxDebug"/>.</exception>
        public GameSpeed(int multiplier)
        {
            if (multiplier < Normal || multiplier > MaxDebug)
            {
                throw new ArgumentOutOfRangeException(nameof(multiplier), multiplier, "a game speed is 1 … 33");
            }

            _minusOne = multiplier - 1;
        }

        /// <summary>Normal speed (also <c>default</c>).</summary>
        public static GameSpeed One => default;

        /// <summary>The multiplier, 1 … 33.</summary>
        public int Multiplier => _minusOne + 1;

        /// <summary>True above <see cref="MaxNormal"/>: a debug speed.</summary>
        public bool IsDebug => Multiplier > MaxNormal;

        /// <inheritdoc />
        public bool Equals(GameSpeed other) => _minusOne == other._minusOne;

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is GameSpeed other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => _minusOne;

        /// <summary>Equality.</summary>
        public static bool operator ==(GameSpeed a, GameSpeed b) => a.Equals(b);

        /// <summary>Inequality.</summary>
        public static bool operator !=(GameSpeed a, GameSpeed b) => !a.Equals(b);

        /// <summary>"×5" (allocates; debug only).</summary>
        public override string ToString() => "×" + Multiplier;
    }
}
