namespace Populous.Conversion.Models.Styles
{
    /// <summary>Points joined by the faces that share them (disjoint sets).</summary>
    internal sealed class PointGroups
    {
        private readonly int[] _parent;

        /// <summary><paramref name="points"/> points, each on its own.</summary>
        public PointGroups(int points)
        {
            _parent = new int[points];
            for (int i = 0; i < points; i++)
            {
                _parent[i] = i;
            }
        }

        /// <summary>The point that stands for the group of <paramref name="point"/>.</summary>
        public int Of(int point)
        {
            while (_parent[point] != point)
            {
                _parent[point] = _parent[_parent[point]];
                point = _parent[point];
            }

            return point;
        }

        /// <summary>Joins the points of <paramref name="face"/>.</summary>
        public void Join(StyleFace face)
        {
            for (int c = 1; c < face.Points.Length; c++)
            {
                _parent[Of(face.Points[c])] = Of(face.Points[0]);
            }
        }
    }
}
