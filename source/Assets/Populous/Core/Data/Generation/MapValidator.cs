using System;
using Populous.Core.Mathematics;

namespace Populous.Data.Generation
{
    /// <summary>
    /// Stage 14 (plan F19.6 §3.9): per seat metrics, fairness = smallest min/max over territory, buildable, trees, wild
    /// and rival steps; the rejections (no room, rivals too close, unreachable on a land type, too many objects).
    /// </summary>
    public static class MapValidator
    {
        /// <summary>Most objects a generated map may have.</summary>
        public const int MaxObjects = 6000;

        /// <summary>Fewest buildable cells within 16 cells of a start (room for 6 buildings).</summary>
        public const int MinBuildable = 96;

        /// <summary>Measures every seat.</summary>
        public static TribeMapMetrics[] Measure(MapGenContext context)
        {
            int side = context.Side;
            int k = context.Starts.Count;
            var territory = new int[k];
            for (int i = 0; i < context.Cells; i++)
            {
                if (context.Territory[i] >= 0)
                {
                    territory[context.Territory[i]]++;
                }
            }

            var buildable = new int[k];
            var trees = new int[k];
            var wild = new int[k];
            var sea = new bool[k];
            for (int s = 0; s < k; s++)
            {
                GenPoint start = context.Starts[s];
                for (int dz = -16; dz <= 16; dz++)
                {
                    for (int dx = -16; dx <= 16; dx++)
                    {
                        if ((dx * dx) + (dz * dz) > 256)
                        {
                            continue;
                        }

                        int j = context.Index(start.CellX + dx, start.CellZ + dz);
                        if (context.Land[j] != 0 && context.Steep[j] == 0)
                        {
                            buildable[s]++;
                        }

                        sea[s] |= context.Land[j] == 0;
                    }
                }

                for (int o = 0; o < context.Objects.Count; o++)
                {
                    MapObject item = context.Objects[o];
                    int d = TorusMath.Distance(item.Position, start, side);
                    if (item.DefinitionId.StartsWith("tree-", StringComparison.Ordinal) && d <= 14 << 16)
                    {
                        trees[s]++;
                    }
                    else if (item.DefinitionId == WildStage.WildId && d <= 24 << 16)
                    {
                        wild[s]++;
                    }
                }
            }

            var index = new int[k];
            AddIndex(index, territory);
            AddIndex(index, buildable);
            AddIndex(index, trees);
            AddIndex(index, wild);
            var metrics = new TribeMapMetrics[k];
            for (int s = 0; s < k; s++)
            {
                metrics[s] = new TribeMapMetrics(territory[s], buildable[s], trees[s], wild[s], context.RivalSteps[s], index[s], sea[s]);
            }

            return metrics;
        }

        /// <summary>Smallest min/max ratio over the metrics (rival steps only when every rival is reachable), %.</summary>
        public static int Fairness(TribeMapMetrics[] metrics)
        {
            int fairness = 100;
            fairness = Math.Min(fairness, Ratio(metrics, m => m.Territory));
            fairness = Math.Min(fairness, Ratio(metrics, m => m.Buildable));
            fairness = Math.Min(fairness, Ratio(metrics, m => m.Trees));
            fairness = Math.Min(fairness, Ratio(metrics, m => m.Wild));
            bool allReach = true;
            for (int s = 0; s < metrics.Length; s++)
            {
                allReach &= metrics[s].RivalSteps >= 0;
            }

            if (allReach)
            {
                fairness = Math.Min(fairness, Ratio(metrics, m => m.RivalSteps));
            }

            return fairness;
        }

        /// <summary>The first rejection that applies, or none.</summary>
        public static MapGenRejection Check(MapGenContext context, TribeMapMetrics[] metrics)
        {
            for (int s = 0; s < metrics.Length; s++)
            {
                if (metrics[s].Buildable < MinBuildable)
                {
                    return MapGenRejection.NoRoom;
                }
            }

            // A quarter of the side apart for up to 4 tribes; with more, the same share of the map each: side × ½ / √k
            // (8 tribes on a ring of 0.32 sit 0.245 apart: the layout's own spacing is fair).
            int k = context.Starts.Count;
            int quarter = k <= 4 ? (context.Side << 16) / 4 : (int)(((long)context.Side << 16) / 2 * Fx.One / ((long)IntMath.Sqrt((ulong)k << 32) * 21 / 20));
            for (int a = 0; a < context.Starts.Count; a++)
            {
                for (int b = a + 1; b < context.Starts.Count; b++)
                {
                    if (TorusMath.Distance(context.Starts[a], context.Starts[b], context.Side) < quarter)
                    {
                        return MapGenRejection.TooClose;
                    }
                }
            }

            if (context.Type.FootReachable)
            {
                for (int s = 0; s < metrics.Length; s++)
                {
                    if (metrics[s].RivalSteps < 0)
                    {
                        return MapGenRejection.Unreachable;
                    }
                }
            }

            return context.Objects.Count > MaxObjects ? MapGenRejection.TooManyObjects : MapGenRejection.None;
        }

        private static void AddIndex(int[] index, int[] values)
        {
            long sum = 0;
            for (int i = 0; i < values.Length; i++)
            {
                sum += values[i];
            }

            for (int i = 0; i < values.Length; i++)
            {
                index[i] += sum == 0 ? 25 : (int)(((values[i] * 25L * values.Length) + (sum / 2)) / sum);
            }
        }

        private static int Ratio(TribeMapMetrics[] metrics, Func<TribeMapMetrics, int> value)
        {
            int min = int.MaxValue;
            int max = 0;
            for (int s = 0; s < metrics.Length; s++)
            {
                int v = value(metrics[s]);
                min = Math.Min(min, v);
                max = Math.Max(max, v);
            }

            return max == 0 ? 100 : (int)(min * 100L / max);
        }
    }
}
