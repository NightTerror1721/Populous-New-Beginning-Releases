using System;
using System.Collections.Generic;
using Populous.Core.Mathematics;

namespace Populous.Data.Generation
{
    /// <summary>
    /// Terrain stages 1-7 of plan F19.6 §3.3: symmetry and starts, potential, coastline at the exact land %, elevation,
    /// inland water, the start-site search of the terrain family (§3.4) with its second pass, seat weights and handicap
    /// discs (§3.7), terraces, thermal slope limit and start plateaus. Integer only; same spec + attempt = same terrain.
    /// </summary>
    public static class TerrainGenerator
    {
        private static readonly int[] Dx4 = { 1, -1, 0, 0 };
        private static readonly int[] Dz4 = { 0, 0, 1, -1 };
        private const int VictoryLand = 4; // cells forced to land round the victory centre (3 × 3 gargoyle + 2 clear + 1)
        private const int VictoryFlat = 3; // radius of its flat disc
        private static readonly int K05 = Fx.Hundredths(5);
        private static readonly int K21 = Fx.Hundredths(21);
        private static readonly int K260 = Fx.Hundredths(260);
        private static readonly int K30 = Fx.Hundredths(30);
        private static readonly int K45 = Fx.Hundredths(45);
        private static readonly int K35 = Fx.Hundredths(35);
        private static readonly int K180 = Fx.Hundredths(180);
        private static readonly int Even = Fx.Hundredths(1);

        /// <summary>The slope limit of a profile: 200 / 384 / 640 (steep also sharpens the relief, <see cref="SharedLayers"/>).</summary>
        public static int SlopeLimit(SlopeProfile profile) =>
            profile == SlopeProfile.Gentle ? 200 : profile == SlopeProfile.Steep ? 640 : 384;

        /// <summary>
        /// The start layout of <paramref name="type"/> for <paramref name="spec"/>: the type's, or a ring round the centre for a
        /// victory gargoyle (<see cref="ProceduralMapSpec.VictoryCentre"/>, plan F19.6 §9.4).
        /// </summary>
        public static StartLayout LayoutOf(MapTypeDefinition type, ProceduralMapSpec spec) =>
            spec != null && spec.VictoryCentre ? StartLayout.Ring : type.ResolvedLayout;

        /// <summary>The symmetry of <paramref name="type"/> for <paramref name="spec"/> (a victory ring: rotation for centre types, else free).</summary>
        public static MapSymmetry SymmetryOf(MapTypeDefinition type, ProceduralMapSpec spec)
        {
            MapSymmetry mode = ResolveSymmetry(type, spec.Symmetry);
            return spec.VictoryCentre && type.Family != MapTypeFamily.Centre ? MapSymmetry.Free : mode;
        }

        /// <summary>True when the starts are searched on the generated terrain (terrain family, free, no victory ring).</summary>
        public static bool IsTerrainFirst(MapTypeDefinition type, ProceduralMapSpec spec) =>
            type.Family == MapTypeFamily.Terrain && !spec.VictoryCentre && SymmetryOf(type, spec) == MapSymmetry.Free;

        /// <summary>The symmetry a type uses for <paramref name="requested"/> (Auto = by family, §3.2).</summary>
        public static MapSymmetry ResolveSymmetry(MapTypeDefinition type, MapSymmetry requested)
        {
            if (type == null)
            {
                throw new ArgumentNullException(nameof(type));
            }

            bool rows = type.ResolvedLayout == StartLayout.Rows;
            MapSymmetry auto = type.Family == MapTypeFamily.Terrain ? MapSymmetry.Free
                : type.Family == MapTypeFamily.Torus ? (rows ? MapSymmetry.Free : MapSymmetry.Translation)
                : MapSymmetry.Rotation;
            MapSymmetry mode = requested == MapSymmetry.Auto ? auto : requested;
            if (type.Family == MapTypeFamily.Centre && mode == MapSymmetry.Translation)
            {
                mode = MapSymmetry.Rotation;
            }

            if (type.Family != MapTypeFamily.Centre && mode == MapSymmetry.Rotation)
            {
                mode = type.Family == MapTypeFamily.Torus && !rows ? MapSymmetry.Translation : MapSymmetry.Free;
            }

            if (rows && mode == MapSymmetry.Translation)
            {
                mode = MapSymmetry.Free;
            }

            return mode;
        }

        /// <summary>
        /// Builds the terrain of <paramref name="spec"/> for attempt <paramref name="attempt"/> (seed + attempt). A terrain-first
        /// type takes <paramref name="starts"/> when given (the sites found on the spec's <see cref="ProceduralMapSpec.Shape"/>)
        /// instead of searching them on this relief.
        /// </summary>
        public static MapGenContext Build(ProceduralMapSpec spec, MapTypeCatalog catalog, int attempt = 0, IReadOnlyList<GenPoint> starts = null) =>
            Build(spec, catalog, attempt, starts, 0);

        /// <summary>As <see cref="Build(ProceduralMapSpec, MapTypeCatalog, int, IReadOnlyList{GenPoint})"/>, searching free sites with stream variant <paramref name="siteVariant"/> (0 = the plain one).</summary>
        internal static MapGenContext Build(ProceduralMapSpec spec, MapTypeCatalog catalog, int attempt, IReadOnlyList<GenPoint> starts, int siteVariant)
        {
            if (spec == null)
            {
                throw new ArgumentNullException(nameof(spec));
            }

            if (catalog == null)
            {
                throw new ArgumentNullException(nameof(catalog));
            }

            MapTypeDefinition type = catalog.Get(spec.TypeId);
            IMapTypeAlgorithm algorithm = MapTypeAlgorithms.Create(type.Algorithm);
            int side = (int)spec.Size;
            int k = spec.Tribes;
            MapSymmetry mode = SymmetryOf(type, spec);
            int b = type.LatticeB > 0 && type.LatticeB < k ? type.LatticeB : TorusMath.LatticeB(k);
            long n = (long)side << 16;
            int vx = (int)(n / k);
            int vz = (int)(n * b / k % n);
            var frame = new SymmetryFrame(mode, k, side, vx, vz);
            var context = new MapGenContext(spec, type, frame, b, AttemptSeed(spec.Seed, attempt))
            {
                LandPercent = spec.LandPercent != 0 ? spec.LandPercent : type.DefaultLand,
                SlopeLimit = SlopeLimit(spec.Slopes ?? type.Slopes),
                TerrainFirst = IsTerrainFirst(type, spec),
            };

            // 1 Starts (terrain-first types search them after the first pass).
            if (!context.TerrainFirst)
            {
                PlaceStarts(context, type, frame, vx, vz);
            }

            algorithm.Prepare(context);
            var discs = new List<ScatterPoint>();
            var discWeights = new List<int>();
            Pass(context, algorithm, discs, discWeights);
            if (context.TerrainFirst)
            {
                context.SetStarts(starts != null && starts.Count == k ? starts : StartSiteSearch.Pick(context, siteVariant));
                context.StartTeams = new int[k];
            }

            // Seat weights and their handicap discs (§3.7).
            int[] weights = SeatWeights(context);
            context.SeatWeight = weights;
            for (int i = 0; i < k; i++)
            {
                if (Math.Abs(weights[i] - Fx.One) > Even)
                {
                    discs.Add(new ScatterPoint(context.Starts[i], Fx.Mul(K21, side << 16)));
                    discWeights.Add(Fx.Mul(weights[i] - Fx.One, K260));
                }
            }

            if (discs.Count > 0 || context.TerrainFirst)
            {
                Pass(context, algorithm, discs, discWeights);
            }

            Terraces(context);
            ClampHeights(context);
            Thermal(context);
            Plateaus(context);
            SteepClasses(context);
            return context;
        }

        /// <summary>Stage 1: lattice, ring or rows (stream "starts").</summary>
        private static void PlaceStarts(MapGenContext context, MapTypeDefinition type, SymmetryFrame frame, int vx, int vz)
        {
            int side = context.Side;
            int k = context.Tribes;
            long n = (long)side << 16;
            StageRandom random = context.StageRng("starts");
            int offset = (random.NextFraction() * Angle.StepsPerTurn) >> 16;
            var starts = new GenPoint[k];
            var teams = new int[k];
            bool free = frame.Mode == MapSymmetry.Free;
            bool victory = context.Spec.VictoryCentre;
            switch (LayoutOf(type, context.Spec))
            {
                case StartLayout.Rows:
                {
                    int per = (k + 1) / 2;
                    int x0 = random.NextCoordinate(side);
                    int z0 = random.NextCoordinate(side);
                    for (int i = 0; i < k; i++)
                    {
                        int team = i % 2;
                        int j = i / 2;
                        long x = x0 + (n * j / per) + (team * n / per / 2);
                        long z = z0 + (team * n / 2);
                        starts[i] = new GenPoint(TorusMath.WrapQ(x, side), TorusMath.WrapQ(z, side));
                        teams[i] = team;
                    }

                    break;
                }

                case StartLayout.Ring:
                {
                    int ring = type.RingPermille > 0 ? type.RingPermille : 320;
                    long radius = n * ring / 1000;
                    int c = frame.Centre;
                    for (int i = 0; i < k; i++)
                    {
                        int steps = offset + (i * Angle.StepsPerTurn / k);
                        if (free && !victory)
                        {
                            steps += ((random.NextFraction() - Fx.Half) * 261) >> 16; // ±0.2 rad
                        }

                        var angle = Angle.FromSteps(steps);
                        long x = c + ((radius * angle.Cos().Raw) >> 16);
                        long z = c + ((radius * angle.Sin().Raw) >> 16);
                        starts[i] = new GenPoint(TorusMath.WrapQ(x, side), TorusMath.WrapQ(z, side));
                    }

                    break;
                }

                default:
                {
                    int x0 = random.NextCoordinate(side);
                    int z0 = random.NextCoordinate(side);
                    int jitter = Fx.Mul(K05, side << 16);
                    for (int i = 0; i < k; i++)
                    {
                        long x = x0 + ((long)i * vx);
                        long z = z0 + ((long)i * vz);
                        if (free)
                        {
                            x += Fx.Mul(random.NextFraction() - Fx.Half, jitter);
                            z += Fx.Mul(random.NextFraction() - Fx.Half, jitter);
                        }

                        starts[i] = new GenPoint(TorusMath.WrapQ(x, side), TorusMath.WrapQ(z, side));
                    }

                    break;
                }
            }

            context.SetStarts(starts);
            context.StartTeams = teams;
        }

        /// <summary>w_i = clamp(0.35, 1.8, (1 + 0.3·adv_i) · (1 ± U·0.45)), stream "inequality".</summary>
        private static int[] SeatWeights(MapGenContext context)
        {
            ProceduralMapSpec spec = context.Spec;
            StageRandom random = context.StageRng("inequality");
            int u = Fx.Hundredths(spec.RandomInequality);
            var weights = new int[context.Tribes];
            for (int i = 0; i < weights.Length; i++)
            {
                int advantage = i < spec.SeatAdvantage.Count ? spec.SeatAdvantage[i] : 0;
                int baseWeight = Fx.One + (advantage * K30);
                int luck = Fx.One + Fx.Mul(random.NextSigned(), Fx.Mul(u, K45));
                weights[i] = Fx.Clamp(Fx.Mul(baseWeight, luck), K35, K180);
            }

            return weights;
        }

        /// <summary>Stages 2-5: potential (+ discs) → coastline at the land % → starts forced to land → elevation → water.</summary>
        private static void Pass(MapGenContext context, IMapTypeAlgorithm algorithm, List<ScatterPoint> discs, List<int> discWeights)
        {
            int side = context.Side;
            int cells = context.Cells;
            int[] potential = context.Potential;
            for (int z = 0; z < side; z++)
            {
                for (int x = 0; x < side; x++)
                {
                    potential[(z * side) + x] = algorithm.Potential(x, z);
                }
            }

            SharedLayers.Coast(context, algorithm, potential);

            // The sea level comes from the map without the handicap discs (plan F19.6 §9.1 K4): a seat's advantage then
            // changes the land round that seat only, never the coastline elsewhere.
            var sorted = (int[])potential.Clone();
            Array.Sort(sorted);
            int threshold = sorted[(int)((long)(100 - context.LandPercent) * (cells - 1) / 100)];
            context.PotentialThreshold = threshold;
            for (int d = 0; d < discs.Count; d++)
            {
                AddDisc(context, potential, discs[d], discWeights[d]);
            }
            byte[] land = context.Land;
            for (int i = 0; i < cells; i++)
            {
                land[i] = potential[i] > threshold ? (byte)1 : (byte)0;
            }

            for (int s = 0; s < context.Starts.Count; s++)
            {
                GenPoint start = context.Starts[s];
                for (int dz = -3; dz <= 3; dz++)
                {
                    for (int dx = -3; dx <= 3; dx++)
                    {
                        land[context.Index(start.CellX + dx, start.CellZ + dz)] = 1;
                    }
                }
            }

            if (context.Spec.VictoryCentre)
            {
                int c = context.Symmetry.Centre >> 16;
                for (int dz = -VictoryLand; dz <= VictoryLand; dz++)
                {
                    for (int dx = -VictoryLand; dx <= VictoryLand; dx++)
                    {
                        land[context.Index(c + dx, c + dz)] = 1;
                    }
                }
            }

            List<int> bridges = context.Type.FootReachable ? Bridges(context) : null;
            CoastDistance(context);
            int[] height = context.Height;
            int[] dc = context.CoastDistance;
            for (int z = 0; z < side; z++)
            {
                for (int x = 0; x < side; x++)
                {
                    int i = (z * side) + x;
                    height[i] = land[i] != 0 ? algorithm.Height(x, z, dc[i], potential[i]) : 0;
                }
            }

            Array.Clear(context.Water, 0, cells);
            Array.Clear(context.Oasis, 0, cells);
            algorithm.CarveWater(new WaterCarver(context));
            for (int i = 0; i < cells; i++)
            {
                if (context.Water[i] != 0)
                {
                    land[i] = 0;
                    height[i] = 0;
                }
            }

            // Bridges stay dry: no lake or river cuts what joins the starts.
            for (int b = 0; bridges != null && b < bridges.Count; b++)
            {
                int i = bridges[b];
                if (land[i] == 0)
                {
                    context.Water[i] = 0;
                    land[i] = 1;
                    height[i] = algorithm.Height(i % side, i / side, dc[i], potential[i]);
                }
            }

            SharedLayers.Heights(context, algorithm);
        }

        /// <summary>4-neighbour BFS distance to the nearest non-land cell (99 when there is none).</summary>
        internal static void CoastDistance(MapGenContext context)
        {
            int side = context.Side;
            int cells = context.Cells;
            int[] dc = context.CoastDistance;
            byte[] land = context.Land;
            var queue = new int[cells];
            int head = 0;
            int tail = 0;
            for (int i = 0; i < cells; i++)
            {
                if (land[i] == 0)
                {
                    dc[i] = 0;
                    queue[tail++] = i;
                }
                else
                {
                    dc[i] = -1;
                }
            }

            while (head < tail)
            {
                int i = queue[head++];
                int x = i % side;
                int z = i / side;
                for (int d = 0; d < 4; d++)
                {
                    int j = (TorusMath.Wrap(z + Dz4[d], side) * side) + TorusMath.Wrap(x + Dx4[d], side);
                    if (dc[j] < 0)
                    {
                        dc[j] = dc[i] + 1;
                        queue[tail++] = j;
                    }
                }
            }

            for (int i = 0; i < cells; i++)
            {
                if (dc[i] < 0)
                {
                    dc[i] = 99;
                }
            }
        }

        /// <summary>Optional terraces: h·(1 − t) + round(h / 64)·64·t, t = terraces / 100.</summary>
        private static void Terraces(MapGenContext context)
        {
            int t = context.Spec.Terraces;
            if (t <= 0)
            {
                return;
            }

            int[] h = context.Height;
            for (int i = 0; i < h.Length; i++)
            {
                if (context.Land[i] != 0)
                {
                    int stepped = ((h[i] + 32) / 64) * 64;
                    h[i] = ((h[i] * (100 - t)) + (stepped * t) + 50) / 100;
                }
            }
        }

        private static void ClampHeights(MapGenContext context)
        {
            int[] h = context.Height;
            for (int i = 0; i < h.Length; i++)
            {
                h[i] = Math.Min(1024, Math.Max(context.Land[i] != 0 ? 16 : 0, h[i]));
            }
        }

        /// <summary>Stage 6: 8 thermal passes clamp a land cell to its neighbours + the slope limit.</summary>
        private static void Thermal(MapGenContext context)
        {
            int side = context.Side;
            int limit = context.SlopeLimit;
            int[] h = context.Height;
            byte[] land = context.Land;
            for (int pass = 0; pass < 8; pass++)
            {
                for (int z = 0; z < side; z++)
                {
                    for (int x = 0; x < side; x++)
                    {
                        int i = (z * side) + x;
                        if (land[i] == 0)
                        {
                            continue;
                        }

                        for (int d = 0; d < 4; d++)
                        {
                            int j = (TorusMath.Wrap(z + Dz4[d], side) * side) + TorusMath.Wrap(x + Dx4[d], side);
                            if (h[i] - h[j] > limit)
                            {
                                h[i] = h[j] + limit;
                            }
                        }
                    }
                }
            }
        }

        // Joins every start's land to the first start's with a 2-cell bridge along the shortest water crossing (plan F19.6
        // §9.1 K2): a type whose rivals must be reachable on foot stays playable when land % or coast cut its land apart.
        // Returns the bridge cells (empty when the starts already share one land).
        private static List<int> Bridges(MapGenContext context)
        {
            var cells = new List<int>();
            int k = context.Starts.Count;
            if (k < 2)
            {
                return cells;
            }

            int side = context.Side;
            int n = context.Cells;
            byte[] land = context.Land;
            var joined = new byte[n];
            var from = new int[n];
            var queue = new int[n];
            Flood(context, context.Index(context.Starts[0]), joined, queue);
            for (int s = 1; s < k; s++)
            {
                int start = context.Index(context.Starts[s]);
                if (joined[start] != 0)
                {
                    continue;
                }

                // Breadth-first from this start over land and water until the joined land is reached.
                for (int i = 0; i < n; i++)
                {
                    from[i] = -2;
                }

                int head = 0;
                int tail = 0;
                queue[tail++] = start;
                from[start] = -1;
                int reached = -1;
                while (head < tail && reached < 0)
                {
                    int i = queue[head++];
                    int x = i % side;
                    int z = i / side;
                    for (int d = 0; d < 4; d++)
                    {
                        int j = (TorusMath.Wrap(z + Dz4[d], side) * side) + TorusMath.Wrap(x + Dx4[d], side);
                        if (from[j] != -2)
                        {
                            continue;
                        }

                        from[j] = i;
                        if (joined[j] != 0)
                        {
                            reached = j;
                            break;
                        }

                        queue[tail++] = j;
                    }
                }

                for (int i = reached; i >= 0; i = from[i])
                {
                    if (land[i] == 0)
                    {
                        land[i] = 1;
                        cells.Add(i);
                    }

                    int across = ((i / side) * side) + TorusMath.Wrap((i % side) + 1, side);
                    int below = (TorusMath.Wrap((i / side) + 1, side) * side) + (i % side);
                    int wide = from[i] >= 0 && from[i] / side == i / side ? below : across; // the neighbour across the way
                    if (land[wide] == 0)
                    {
                        land[wide] = 1;
                        cells.Add(wide);
                    }
                }

                Flood(context, start, joined, queue);
            }

            return cells;
        }

        // Marks the land connected to cell `seed` (4-neighbours, wrapped) in `joined`.
        private static void Flood(MapGenContext context, int seed, byte[] joined, int[] queue)
        {
            int side = context.Side;
            byte[] land = context.Land;
            if (land[seed] == 0 || joined[seed] != 0)
            {
                return;
            }

            int head = 0;
            int tail = 0;
            queue[tail++] = seed;
            joined[seed] = 1;
            while (head < tail)
            {
                int i = queue[head++];
                int x = i % side;
                int z = i / side;
                for (int d = 0; d < 4; d++)
                {
                    int j = (TorusMath.Wrap(z + Dz4[d], side) * side) + TorusMath.Wrap(x + Dx4[d], side);
                    if (land[j] != 0 && joined[j] == 0)
                    {
                        joined[j] = 1;
                        queue[tail++] = j;
                    }
                }
            }
        }

        // Adds one handicap disc to the potential, over its bounding square only.
        private static void AddDisc(MapGenContext context, int[] potential, ScatterPoint disc, int weight)
        {
            int side = context.Side;
            int reach = Math.Min((side - 1) / 2, (disc.Radius >> 16) + 2);
            int cx = disc.Point.CellX;
            int cz = disc.Point.CellZ;
            for (int dz = -reach; dz <= reach; dz++)
            {
                for (int dx = -reach; dx <= reach; dx++)
                {
                    int x = TorusMath.Wrap(cx + dx, side);
                    int z = TorusMath.Wrap(cz + dz, side);
                    int i = (z * side) + x;
                    long e = (long)potential[i] + ShapePrimitives.Disc(x << 16, z << 16, disc.Point.X, disc.Point.Z, disc.Radius, weight, side);
                    potential[i] = (int)Math.Max(int.MinValue / 2, Math.Min(int.MaxValue / 2, e));
                }
            }
        }

        /// <summary>
        /// Stage 7: a plateau of radius SR·√w (3-14) at the local mean height (60-560) round every start, 5-cell ramps.
        /// </summary>
        private static void Plateaus(MapGenContext context)
        {
            int k = context.Starts.Count;
            int baseRadius = context.Spec.StartRadius;
            var radii = new int[k];
            int[] h = context.Height;
            byte[] land = context.Land;
            for (int s = 0; s < k; s++)
            {
                int w = s < context.SeatWeight.Length ? context.SeatWeight[s] : Fx.One;
                int sr = Fx.Clamp(((baseRadius * Fx.Sqrt(w)) + Fx.Half) >> 16, 3, 14);
                radii[s] = sr;
                GenPoint start = context.Starts[s];
                int sx = start.CellX;
                int sz = start.CellZ;
                long sum = 0;
                int count = 0;
                for (int dz = -sr; dz <= sr; dz++)
                {
                    for (int dx = -sr; dx <= sr; dx++)
                    {
                        int j = context.Index(sx + dx, sz + dz);
                        if (land[j] != 0)
                        {
                            sum += h[j];
                            count++;
                        }
                    }
                }

                int target = Fx.Clamp(count > 0 ? (int)(sum / count) : 200, 60, 560);
                int reach = sr + 5;
                for (int dz = -reach; dz <= reach; dz++)
                {
                    for (int dx = -reach; dx <= reach; dx++)
                    {
                        int d = Fx.Hypot((long)dx << 16, (long)dz << 16);
                        int j = context.Index(sx + dx, sz + dz);
                        if (d <= sr << 16)
                        {
                            land[j] = 1;
                            context.Water[j] = 0;
                            h[j] = target;
                        }
                        else if (d <= reach << 16 && land[j] != 0)
                        {
                            int t = (d - (sr << 16)) / 5;
                            h[j] = Units(((long)target * (Fx.One - t)) + ((long)h[j] * t));
                        }
                    }
                }
            }

            context.PlateauRadius = radii;
            if (context.Spec.VictoryCentre)
            {
                int c = context.Symmetry.Centre >> 16;
                Flatten(context, c, c, VictoryFlat);
            }
        }

        // A dry flat disc of radius r at (cx, cz), blended over 5 cells (as a start plateau), at the mean land height round it.
        private static void Flatten(MapGenContext context, int cx, int cz, int r)
        {
            int[] h = context.Height;
            byte[] land = context.Land;
            long sum = 0;
            int count = 0;
            for (int dz = -r; dz <= r; dz++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    int j = context.Index(cx + dx, cz + dz);
                    if (land[j] != 0)
                    {
                        sum += h[j];
                        count++;
                    }
                }
            }

            int target = Fx.Clamp(count > 0 ? (int)(sum / count) : 200, 60, 560);
            int reach = r + 5;
            for (int dz = -reach; dz <= reach; dz++)
            {
                for (int dx = -reach; dx <= reach; dx++)
                {
                    int d = Fx.Hypot((long)dx << 16, (long)dz << 16);
                    int j = context.Index(cx + dx, cz + dz);
                    if (d <= r << 16)
                    {
                        land[j] = 1;
                        context.Water[j] = 0;
                        h[j] = target;
                    }
                    else if (d <= reach << 16 && land[j] != 0)
                    {
                        int t = (d - (r << 16)) / 5;
                        h[j] = Units(((long)target * (Fx.One - t)) + ((long)h[j] * t));
                    }
                }
            }
        }

        /// <summary>Steep class per cell: max neighbour |Δh| &gt; 384 → 2, &gt; 160 → 1, else 0.</summary>
        internal static void SteepClasses(MapGenContext context)
        {
            int side = context.Side;
            int[] h = context.Height;
            for (int z = 0; z < side; z++)
            {
                for (int x = 0; x < side; x++)
                {
                    int i = (z * side) + x;
                    int m = 0;
                    for (int d = 0; d < 4; d++)
                    {
                        int j = (TorusMath.Wrap(z + Dz4[d], side) * side) + TorusMath.Wrap(x + Dx4[d], side);
                        m = Math.Max(m, Math.Abs(h[i] - h[j]));
                    }

                    context.Steep[i] = m > 384 ? (byte)2 : m > 160 ? (byte)1 : (byte)0;
                }
            }
        }

        private static int Units(long q16) => (int)((q16 + Fx.Half) >> 16);

        /// <summary>
        /// The seed of attempt <paramref name="attempt"/>: the spec's own for the first, then mixed (seeds N and N + 1 share
        /// no attempt).
        /// </summary>
        public static ulong AttemptSeed(ulong seed, int attempt) =>
            attempt == 0 ? seed : StageRandom.Mix(seed ^ unchecked(0x9E3779B97F4A7C15UL * (ulong)attempt));
    }
}
