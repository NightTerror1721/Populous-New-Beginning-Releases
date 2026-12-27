using System;

namespace Populous.Simulation.Navigation
{
    /// <summary>What a mover follows: a stored path of one layer, or a direct (air) route to its goal (plan F7.6, D15).</summary>
    public readonly struct RouteRef : IEquatable<RouteRef>
    {
        private const sbyte DirectLayer = -1;

        private RouteRef(sbyte layer, PathHandle path)
        {
            Layer = layer;
            Path = path;
        }

        /// <summary>Layer index of the path, or −1 for a direct route.</summary>
        public sbyte Layer { get; }

        /// <summary>The stored path (none for a direct route).</summary>
        public PathHandle Path { get; }

        /// <summary>A direct (air) route: the shorter wrapped straight line to the goal.</summary>
        public static RouteRef Direct => new RouteRef(DirectLayer, PathHandle.None);

        /// <summary>No route.</summary>
        public static RouteRef None => default;

        /// <summary>True for a direct route.</summary>
        public bool IsDirect => Layer == DirectLayer;

        /// <summary>True when there is no route.</summary>
        public bool IsNone => !IsDirect && Path.IsNone;

        /// <summary>A reference exactly as a save wrote it (plan F17.3): its layer and path, unchecked.</summary>
        internal static RouteRef FromSaved(sbyte layer, PathHandle path) => new RouteRef(layer, path);

        /// <summary>A stored path of layer <paramref name="layer"/>.</summary>
        public static RouteRef Stored(int layer, PathHandle path)
        {
            if (layer < 0 || layer > sbyte.MaxValue)
            {
                throw new ArgumentOutOfRangeException(nameof(layer));
            }

            return new RouteRef((sbyte)layer, path);
        }

        /// <inheritdoc />
        public bool Equals(RouteRef other) => Layer == other.Layer && Path.Equals(other.Path);

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is RouteRef other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => Layer ^ (Path.GetHashCode() << 4);
    }
}
