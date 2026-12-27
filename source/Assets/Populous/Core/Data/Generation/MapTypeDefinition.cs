using System;

namespace Populous.Data.Generation
{
    /// <summary>
    /// One map type of <c>map-types.json</c> (plan F19.6 §3.5): which terrain algorithm builds it and the defaults it
    /// brings (land %, slopes, world group, tree factor, start ring, lattice b, head placement). A mod may add types that
    /// reuse a shipped algorithm with other defaults.
    /// </summary>
    public sealed class MapTypeDefinition
    {
        /// <summary>A map type.</summary>
        /// <param name="id">Lower-case id ("caldera").</param>
        /// <param name="algorithm">Registered algorithm name ("Caldera").</param>
        /// <param name="family">Terrain, Torus or Centre.</param>
        /// <param name="layout">Start layout; Auto = by family.</param>
        /// <param name="defaultLand">Land % (15-90).</param>
        /// <param name="slopes">Default slope profile.</param>
        /// <param name="worldGroup">World group for the Auto world.</param>
        /// <param name="treeFactor">Tree density factor, per mille (1000 = ×1).</param>
        /// <param name="ringPermille">Start ring radius of centre types, per mille of the side (0 = 320).</param>
        /// <param name="latticeB">Lattice b of torus types (0 = the best for the player count).</param>
        /// <param name="heads">Head placement forced by the type, or null to take the spec's.</param>
        /// <param name="footReachable">Whether every rival must be reachable on foot (false: water types).</param>
        /// <param name="oasisForest">Whether trees grow only round the type's oases (dunes).</param>
        public MapTypeDefinition(string id, string algorithm, MapTypeFamily family, StartLayout layout, int defaultLand,
            SlopeProfile slopes, string worldGroup, int treeFactor, int ringPermille, int latticeB, HeadPlacement? heads,
            bool footReachable, bool oasisForest)
        {
            if (string.IsNullOrEmpty(id))
            {
                throw new ArgumentException("a map type needs an id", nameof(id));
            }

            if (string.IsNullOrEmpty(algorithm))
            {
                throw new ArgumentException("a map type needs an algorithm", nameof(algorithm));
            }

            if (defaultLand < MinLand || defaultLand > MaxLand)
            {
                throw new ArgumentOutOfRangeException(nameof(defaultLand));
            }

            Id = id;
            Algorithm = algorithm;
            Family = family;
            Layout = layout;
            DefaultLand = defaultLand;
            Slopes = slopes;
            WorldGroup = worldGroup ?? string.Empty;
            TreeFactor = treeFactor;
            RingPermille = ringPermille;
            LatticeB = latticeB;
            Heads = heads;
            FootReachable = footReachable;
            OasisForest = oasisForest;
        }

        /// <summary>Least land %.</summary>
        public const int MinLand = 15;

        /// <summary>Most land %.</summary>
        public const int MaxLand = 90;

        /// <summary>Lower-case id.</summary>
        public string Id { get; }

        /// <summary>Registered algorithm name.</summary>
        public string Algorithm { get; }

        /// <summary>Terrain, Torus or Centre.</summary>
        public MapTypeFamily Family { get; }

        /// <summary>Start layout (Auto = by family).</summary>
        public StartLayout Layout { get; }

        /// <summary>Default land %.</summary>
        public int DefaultLand { get; }

        /// <summary>Default slope profile.</summary>
        public SlopeProfile Slopes { get; }

        /// <summary>World group of the Auto world.</summary>
        public string WorldGroup { get; }

        /// <summary>Tree density factor, per mille.</summary>
        public int TreeFactor { get; }

        /// <summary>Start ring radius of centre types, per mille of the side (0 = 320).</summary>
        public int RingPermille { get; }

        /// <summary>Lattice b of torus types (0 = best).</summary>
        public int LatticeB { get; }

        /// <summary>Head placement forced by the type (null = the spec's).</summary>
        public HeadPlacement? Heads { get; }

        /// <summary>Every rival reachable on foot.</summary>
        public bool FootReachable { get; }

        /// <summary>Trees only round oases.</summary>
        public bool OasisForest { get; }

        /// <summary>The start layout this type uses: its own, or Search / Lattice / Ring by family.</summary>
        public StartLayout ResolvedLayout =>
            Layout != StartLayout.Auto ? Layout
            : Family == MapTypeFamily.Terrain ? StartLayout.Search
            : Family == MapTypeFamily.Centre ? StartLayout.Ring
            : StartLayout.Lattice;
    }
}
