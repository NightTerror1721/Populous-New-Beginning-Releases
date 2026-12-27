namespace Populous.Simulation.Diagnostics
{
    /// <summary>The phases of a benchmark match, in the order they run (plan F18.1 P0).</summary>
    public enum StressPhase : byte
    {
        /// <summary>No orders: everyone idles in their village (base cost per person).</summary>
        Calm = 0,

        /// <summary>Every tribe sends its people across its own side in groups (routes, shared paths, the route queue).</summary>
        March = 1,

        /// <summary>The land rises and falls under the villages while the groups walk back (navigation refresh, replans).</summary>
        Terrain = 2,

        /// <summary>Insect plagues on every village and volcanoes between the fronts (effects, swarms, lava).</summary>
        Effects = 3,

        /// <summary>Every tribe attacks the facing enemy village (fights, target searches, dense cells).</summary>
        Battle = 4,
    }
}
