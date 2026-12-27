using Populous.Core.Identity;
using Populous.Core.Mathematics;

namespace Populous.Data.Generation
{
    /// <summary>
    /// Stage 12 (plan F19.6 §3.3): plant-1/2 on coasts (one cell from water) and slopes, 0.4 per 100 land cells, off the
    /// plateaus and free cells only. Look only. Stream "decoration".
    /// </summary>
    public static class DecorationStage
    {
        /// <summary>Places the plants.</summary>
        public static void Run(MapGenContext context)
        {
            int side = context.Side;
            StageRandom random = context.StageRng("decoration"); // one candidate stream per try: a taken spot shifts no plant
            int target = (ForestStage.CountLand(context) * 4) / 1000;
            int placed = 0;
            for (int guard = 0; placed < target && guard < target * 40; guard++)
            {
                CandidateRandom c = random.Candidate(guard);
                int x = c.NextInt(side);
                int z = c.NextInt(side);
                int i = (z * side) + x;
                bool coast = context.CoastDistance[i] == 1;
                if (!(coast || context.Steep[i] == 1) || !ForestStage.CanGrow(context, (long)x << 16, (long)z << 16))
                {
                    continue;
                }

                context.Occupied[i] = 1;
                string plant = c.NextInt(2) == 0 ? "plant-1" : "plant-2";
                context.Objects.Add(new MapObject(EntityKind.Scenery, plant, TribeId.Neutral, GenPoint.OfCell(x, z), c.NextInt(Angle.StepsPerTurn)));
                placed++;
            }
        }
    }
}
