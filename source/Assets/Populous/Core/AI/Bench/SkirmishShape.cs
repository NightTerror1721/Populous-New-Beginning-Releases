namespace Populous.AI.Bench
{
    /// <summary>The kind of land a generated skirmish map has (plan F15.12).</summary>
    public enum SkirmishShape : byte
    {
        /// <summary>One landmass with sea round it: every tribe on foot from every other.</summary>
        Continent = 0,

        /// <summary>One island per tribe: no foot route between tribes (boats, balloons, bridges).</summary>
        Islands = 1,

        /// <summary>A continent crossed by high ridges, with flat valleys round the starts (ridges may cut foot routes: not checked).</summary>
        Mountains = 2,
    }
}
