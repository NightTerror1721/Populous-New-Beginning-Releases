namespace Populous.Data.Generation
{
    /// <summary>A scattered feature of a map type: a centre and a radius (Q16 cells).</summary>
    public readonly struct ScatterPoint
    {
        /// <summary>Centre.</summary>
        public readonly GenPoint Point;

        /// <summary>Radius, Q16 cells.</summary>
        public readonly int Radius;

        /// <summary>A feature at <paramref name="point"/> of radius <paramref name="radius"/>.</summary>
        public ScatterPoint(GenPoint point, int radius)
        {
            Point = point;
            Radius = radius;
        }
    }
}
