using System;

namespace Populous.Data.Generation
{
    /// <summary>
    /// Stage 8 (plan F19.6 §3.3): multi-source walk from every start over walkable land (8 neighbours, |Δh| ≤ 384). A
    /// cell belongs to the first start to reach it; where two territories touch, the walking distance between the starts
    /// is a contact. A start with no contact cannot reach a rival on foot.
    /// </summary>
    public static class TerritoryStage
    {
        /// <summary>The largest height step a walker takes.</summary>
        public const int WalkableStep = 384;

        private static readonly int[] Dx8 = { 1, -1, 0, 0, 1, 1, -1, -1 };
        private static readonly int[] Dz8 = { 0, 0, 1, -1, 1, -1, 1, -1 };

        /// <summary>Fills <see cref="MapGenContext.Territory"/>, <see cref="MapGenContext.WalkSteps"/> and the rival steps.</summary>
        public static void Run(MapGenContext context)
        {
            int side = context.Side;
            int cells = context.Cells;
            int[] territory = context.Territory;
            int[] steps = context.WalkSteps;
            byte[] land = context.Land;
            int[] h = context.Height;
            for (int i = 0; i < cells; i++)
            {
                territory[i] = -1;
                steps[i] = -1;
            }

            int k = context.Starts.Count;
            var contact = new int[k];
            for (int s = 0; s < k; s++)
            {
                contact[s] = int.MaxValue;
            }

            var queue = new int[cells];
            int head = 0;
            int tail = 0;
            for (int s = 0; s < k; s++)
            {
                int j = context.Index(context.Starts[s]);
                if (territory[j] < 0)
                {
                    territory[j] = s;
                    steps[j] = 0;
                    queue[tail++] = j;
                }
            }

            while (head < tail)
            {
                int i = queue[head++];
                int x = i % side;
                int z = i / side;
                for (int d = 0; d < 8; d++)
                {
                    int j = (TorusMath.Wrap(z + Dz8[d], side) * side) + TorusMath.Wrap(x + Dx8[d], side);
                    if (land[j] == 0 || Math.Abs(h[i] - h[j]) > WalkableStep)
                    {
                        continue;
                    }

                    if (territory[j] < 0)
                    {
                        territory[j] = territory[i];
                        steps[j] = steps[i] + 1;
                        queue[tail++] = j;
                    }
                    else if (territory[j] != territory[i])
                    {
                        int walk = steps[i] + steps[j] + 1;
                        contact[territory[i]] = Math.Min(contact[territory[i]], walk);
                        contact[territory[j]] = Math.Min(contact[territory[j]], walk);
                    }
                }
            }

            for (int s = 0; s < k; s++)
            {
                if (contact[s] == int.MaxValue)
                {
                    contact[s] = -1;
                }
            }

            context.RivalSteps = contact;
        }
    }
}
