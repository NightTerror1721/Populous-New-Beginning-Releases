namespace Populous.Simulation.Entities
{
    /// <summary>How far a scenery is broken (<see cref="SceneryData.Break"/>; the statue that wakes an angel).</summary>
    public static class SceneryBreak
    {
        /// <summary>Its own look.</summary>
        public const byte Whole = 0;

        /// <summary>Its breakable look, its faces flying off stage by stage (object byte +6 = 10).</summary>
        public const byte Breaking = 1;

        /// <summary>Done: used for good (object byte +6 = 5).</summary>
        public const byte Broken = 2;
    }
}
