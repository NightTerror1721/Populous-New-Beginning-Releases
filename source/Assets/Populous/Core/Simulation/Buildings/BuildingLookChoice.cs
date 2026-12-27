namespace Populous.Simulation.Buildings
{
    /// <summary>
    /// Which of its look's choices a building or a scenery item shows, picked from its cell so a hut keeps its shape and
    /// two huts side by side usually differ. The one rule for the model drawn and for the points of that model's shape
    /// (a hut's spawn point, door and chimneys, <see cref="BuildingPoints"/>). Pure.
    /// </summary>
    public static class BuildingLookChoice
    {
        /// <summary>The choice (0 … <paramref name="choices"/> − 1) of the thing on cell (<paramref name="cellX"/>, <paramref name="cellZ"/>).</summary>
        public static int At(int cellX, int cellZ, int choices) =>
            choices <= 1 ? 0 : (int)(((uint)((cellX * 73856093) ^ (cellZ * 19349663))) % (uint)choices);
    }
}
