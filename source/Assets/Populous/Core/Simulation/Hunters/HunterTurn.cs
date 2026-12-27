namespace Populous.Simulation.Hunters
{
    /// <summary>What a hunter's sub-state tells the rest of its turn (bVar8, bVar10, bVar11).</summary>
    internal struct HunterTurn
    {
        /// <summary>Its end (lifetime, kills, explosion) is checked after the sub-state (bVar9).</summary>
        public bool Check;

        /// <summary>It roams (wander, choose, travel, approach: bVar8): the statue's first angel becomes focused.</summary>
        public bool Roaming;

        /// <summary>Its victim is held at its hand after the flight (bVar10).</summary>
        public bool Holding;

        /// <summary>It threw its victim this turn: the explosion at its hand (bVar11).</summary>
        public bool Released;
    }
}
