using System;
using System.Collections.Generic;
using Populous.Core.Spatial;

namespace Populous.Data.Generation
{
    /// <summary>
    /// Everything the procedural generator needs (plan F19.6 §3.10). Immutable; build it with <see cref="Builder"/>. The
    /// same spec always gives the same map on every machine.
    /// </summary>
    public sealed class ProceduralMapSpec
    {
        /// <summary>Fewest tribes.</summary>
        public const int MinTribes = 2;

        /// <summary>Most tribes.</summary>
        public const int MaxTribes = 8;

        private readonly int[] _teams;
        private readonly int[] _seatAdvantage;

        private ProceduralMapSpec(Builder b)
        {
            Size = b.Size;
            TypeId = b.TypeId;
            Tribes = b.Tribes;
            Seed = b.Seed;
            Symmetry = b.Symmetry;
            LandPercent = b.LandPercent;
            CoastIrregularity = b.CoastIrregularity;
            Relief = b.Relief;
            Roughness = b.Roughness;
            Mountains = b.Mountains;
            Terraces = b.Terraces;
            Slopes = b.Slopes;
            StartRadius = b.StartRadius;
            TreesPercent = b.TreesPercent;
            Clumping = b.Clumping;
            WildPercent = b.WildPercent;
            Heads = b.Heads ?? StoneHeadSpec.Default;
            RandomInequality = b.RandomInequality;
            SurpriseInequality = b.SurpriseInequality;
            VictoryCentre = b.VictoryCentre;
            World = b.World;
            _teams = new int[b.Tribes];
            _seatAdvantage = new int[b.Tribes];
            for (int i = 0; i < b.Tribes; i++)
            {
                _teams[i] = b.Teams != null && i < b.Teams.Count ? b.Teams[i] : 0;
                _seatAdvantage[i] = b.SeatAdvantage != null && i < b.SeatAdvantage.Count ? b.SeatAdvantage[i] : 0;
            }
        }

        /// <summary>Map side.</summary>
        public MapSize Size { get; }

        /// <summary>Map type id (<c>map-types.json</c>).</summary>
        public string TypeId { get; }

        /// <summary>Tribes, 2-8.</summary>
        public int Tribes { get; }

        /// <summary>The seed.</summary>
        public ulong Seed { get; }

        /// <summary>Symmetry (Auto = by family).</summary>
        public MapSymmetry Symmetry { get; }

        /// <summary>Team per seat (0 = none); the strait puts each team on its own land band.</summary>
        public IReadOnlyList<int> Teams => _teams;

        /// <summary>Land %, 15-90, or 0 for the type's default.</summary>
        public int LandPercent { get; }

        /// <summary>Domain-warp strength, 0-100.</summary>
        public int CoastIrregularity { get; }

        /// <summary>Mean land height, 0-100.</summary>
        public int Relief { get; }

        /// <summary>fBm octaves / detail, 0-100.</summary>
        public int Roughness { get; }

        /// <summary>Height of the type's ridges and peaks, 0-100.</summary>
        public int Mountains { get; }

        /// <summary>Quantise heights to ×64, 0-100.</summary>
        public int Terraces { get; }

        /// <summary>Slope profile, or null for the type's default.</summary>
        public SlopeProfile? Slopes { get; }

        /// <summary>Start plateau radius in cells, 4-12.</summary>
        public int StartRadius { get; }

        /// <summary>Tree density, 0-200 %.</summary>
        public int TreesPercent { get; }

        /// <summary>Scattered (0) to dense (100) forests.</summary>
        public int Clumping { get; }

        /// <summary>Wild people density, 0-200 %.</summary>
        public int WildPercent { get; }

        /// <summary>Stone heads.</summary>
        public StoneHeadSpec Heads { get; }

        /// <summary>Terrain advantage per seat, −2 … +2 (plan F19.6 §3.7).</summary>
        public IReadOnlyList<int> SeatAdvantage => _seatAdvantage;

        /// <summary>Seeded random advantage on top, 0-100 (100 = up to ±45 %).</summary>
        public int RandomInequality { get; }

        /// <summary>Hide who got the advantage (the preview shows no terrain index).</summary>
        public bool SurpriseInequality { get; }

        /// <summary>
        /// Starts on a ring round the map centre whatever the type, the centre dry and flat (plan F19.6 §9.4: the victory
        /// gargoyle goes there, as far from every start). Set by the skirmish builder when the gargoyle is on.
        /// </summary>
        public bool VictoryCentre { get; }

        /// <summary>The world (look).</summary>
        public WorldChoice World { get; }

        /// <summary>
        /// The spec with only what shapes the land (size, type, tribes, seed, symmetry, teams, land %, coast) and the rest at
        /// the defaults: the generator picks its attempt and the free starts from it, so relief, mountains, trees and the
        /// rest change only their own part of the map.
        /// </summary>
        public ProceduralMapSpec Shape() => new Builder
        {
            Size = Size,
            TypeId = TypeId,
            Tribes = Tribes,
            Seed = Seed,
            Symmetry = Symmetry,
            Teams = _teams,
            LandPercent = LandPercent,
            CoastIrregularity = CoastIrregularity,
            VictoryCentre = VictoryCentre,
        }.Build();

        /// <summary>A text equal for two specs with the same <see cref="Shape"/>.</summary>
        public string ShapeKey => TypeId + "|" + (int)Size + "|" + Tribes + "|" + Seed + "|" + (int)Symmetry + "|" + LandPercent + "|"
            + CoastIrregularity + "|" + string.Join(",", _teams) + (VictoryCentre ? "|v" : string.Empty);

        /// <summary>
        /// The spec the generator picks its attempt and free starts from (plan F19.6 §9.1 K1): size, type, tribes, seed and
        /// symmetry, with land % and coast at the type's defaults, and the teams only where they place the starts
        /// (<paramref name="keepTeams"/>: rows). Land %, coast and every other value then reshape that same map.
        /// </summary>
        public ProceduralMapSpec BaseShape(bool keepTeams) => new Builder
        {
            Size = Size,
            TypeId = TypeId,
            Tribes = Tribes,
            Seed = Seed,
            Symmetry = Symmetry,
            Teams = keepTeams ? _teams : null,
            VictoryCentre = VictoryCentre,
        }.Build();

        /// <summary>A text equal for two specs with the same <see cref="BaseShape"/>.</summary>
        public string BaseShapeKey(bool keepTeams) => TypeId + "|" + (int)Size + "|" + Tribes + "|" + Seed + "|" + (int)Symmetry + "|"
            + (keepTeams ? string.Join(",", _teams) : string.Empty) + (VictoryCentre ? "|v" : string.Empty);

        /// <summary>True when land % and coast are the type's defaults (the spec's own map is its base shape's).</summary>
        public bool HasBaseLand => LandPercent == 0 && CoastIrregularity == SharedLayers.CoastDefault;

        /// <summary>Mutable settings with the plan's defaults; <see cref="Build"/> checks them.</summary>
        public sealed class Builder
        {
            /// <summary>Map side (128).</summary>
            public MapSize Size = MapSize.Medium;

            /// <summary>Map type id ("pangea").</summary>
            public string TypeId = "pangea";

            /// <summary>Tribes (4).</summary>
            public int Tribes = 4;

            /// <summary>Seed.</summary>
            public ulong Seed;

            /// <summary>Symmetry (Auto).</summary>
            public MapSymmetry Symmetry = MapSymmetry.Auto;

            /// <summary>Team per seat (null = none).</summary>
            public IReadOnlyList<int> Teams;

            /// <summary>Land % (0 = type default).</summary>
            public int LandPercent;

            /// <summary>Coast irregularity (55).</summary>
            public int CoastIrregularity = 55;

            /// <summary>Relief (45).</summary>
            public int Relief = 45;

            /// <summary>Roughness (45).</summary>
            public int Roughness = 45;

            /// <summary>Mountains (30).</summary>
            public int Mountains = 30;

            /// <summary>Terraces (0).</summary>
            public int Terraces;

            /// <summary>Slope profile (null = type default).</summary>
            public SlopeProfile? Slopes;

            /// <summary>Start plateau radius (7).</summary>
            public int StartRadius = 7;

            /// <summary>Trees % (100).</summary>
            public int TreesPercent = 100;

            /// <summary>Clumping (60).</summary>
            public int Clumping = 60;

            /// <summary>Wild % (100).</summary>
            public int WildPercent = 100;

            /// <summary>Stone heads (null = <see cref="StoneHeadSpec.Default"/>).</summary>
            public StoneHeadSpec Heads;

            /// <summary>Advantage per seat (null = even).</summary>
            public IReadOnlyList<int> SeatAdvantage;

            /// <summary>Random inequality (0).</summary>
            public int RandomInequality;

            /// <summary>Hide the advantage.</summary>
            public bool SurpriseInequality;

            /// <summary>Ring starts round a dry centre (false).</summary>
            public bool VictoryCentre;

            /// <summary>World (Auto).</summary>
            public WorldChoice World = WorldChoice.Auto;

            /// <summary>The checked spec.</summary>
            /// <exception cref="ArgumentOutOfRangeException">A value out of its range.</exception>
            public ProceduralMapSpec Build()
            {
                if (string.IsNullOrEmpty(TypeId))
                {
                    throw new ArgumentException("a spec needs a map type", nameof(TypeId));
                }

                Check(Tribes, MinTribes, MaxTribes, nameof(Tribes));
                if (!MapMetrics.IsSupported((int)Size))
                {
                    throw new ArgumentOutOfRangeException(nameof(Size), Size, "not a supported map size");
                }
                if (LandPercent != 0)
                {
                    Check(LandPercent, MapTypeDefinition.MinLand, MapTypeDefinition.MaxLand, nameof(LandPercent));
                }

                Check(CoastIrregularity, 0, 100, nameof(CoastIrregularity));
                Check(Relief, 0, 100, nameof(Relief));
                Check(Roughness, 0, 100, nameof(Roughness));
                Check(Mountains, 0, 100, nameof(Mountains));
                Check(Terraces, 0, 100, nameof(Terraces));
                Check(StartRadius, 4, 12, nameof(StartRadius));
                Check(TreesPercent, 0, 200, nameof(TreesPercent));
                Check(Clumping, 0, 100, nameof(Clumping));
                Check(WildPercent, 0, 200, nameof(WildPercent));
                Check(RandomInequality, 0, 100, nameof(RandomInequality));
                for (int i = 0; SeatAdvantage != null && i < SeatAdvantage.Count; i++)
                {
                    Check(SeatAdvantage[i], -2, 2, nameof(SeatAdvantage));
                }

                return new ProceduralMapSpec(this);
            }

            private static void Check(int value, int min, int max, string name)
            {
                if (value < min || value > max)
                {
                    throw new ArgumentOutOfRangeException(name, value, name + " must be " + min + " … " + max);
                }
            }
        }
    }
}
