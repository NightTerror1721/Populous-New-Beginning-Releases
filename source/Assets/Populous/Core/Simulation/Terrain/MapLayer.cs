using System;
using Populous.Core.Spatial;

namespace Populous.Simulation.Terrain
{
    /// <summary>
    /// One N × N array of <typeparamref name="T"/> over the map, z-major (index = x + z · N), with wrapped access: any
    /// integer x, z is valid and is taken modulo N with the metrics' mask, because the map wraps at its edges. One
    /// layer per concern (heights, derived cell data, later ownership or visibility), each owned by the system that
    /// writes it: a structure of arrays instead of one big struct per cell. Allocated once when the map is created.
    /// </summary>
    /// <typeparam name="T">Plain value stored per cell or point.</typeparam>
    public sealed class MapLayer<T> where T : unmanaged
    {
        private readonly T[] _values;
        private readonly int _mask;
        private readonly int _shift;

        /// <summary>A layer of <c>default(T)</c> values for a map of the given size.</summary>
        /// <exception cref="ArgumentException"><paramref name="metrics"/> is <c>default</c>.</exception>
        public MapLayer(MapMetrics metrics)
        {
            if (!metrics.IsValid)
            {
                throw new ArgumentException("the metrics were never built for a map size", nameof(metrics));
            }

            Metrics = metrics;
            _mask = metrics.CellMask;
            _shift = metrics.CellShift;
            _values = new T[metrics.CellCount];
        }

        /// <summary>Size and wrapping of the map this layer covers.</summary>
        public MapMetrics Metrics { get; }

        /// <summary>The value at column <paramref name="x"/>, row <paramref name="z"/>, both wrapped.</summary>
        public ref T this[int x, int z] => ref _values[(x & _mask) + ((z & _mask) << _shift)];

        /// <summary>The value of a cell or point, wrapped.</summary>
        public ref T this[CellCoord cell] => ref _values[(cell.X & _mask) + ((cell.Z & _mask) << _shift)];

        /// <summary>The value at a z-major index, 0 … CellCount − 1 (no wrapping; out of range throws).</summary>
        public ref T AtIndex(int index) => ref _values[index];

        /// <summary>Every value, z-major.</summary>
        public Span<T> AsSpan() => _values;

        /// <summary>Every value, z-major, read-only.</summary>
        public ReadOnlySpan<T> AsReadOnlySpan() => _values;

        /// <summary>Sets every value to <paramref name="value"/>.</summary>
        public void Fill(T value) => Array.Fill(_values, value);
    }
}
