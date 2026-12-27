namespace Populous.Simulation.Events
{
    /// <summary>
    /// One thing that happened in the simulation: the tick it happened on, its kind and four 64-bit arguments whose
    /// meaning the kind defines. A fixed-size value (no references), so a buffer of them costs no garbage. Typed views
    /// (<see cref="TerrainChangedEvent"/>, <see cref="CommandRejectedEvent"/>…) create and read them.
    /// </summary>
    public readonly struct SimEvent
    {
        /// <summary>An event.</summary>
        public SimEvent(long tick, SimEventKind kind, long a, long b, long c, long d)
        {
            Tick = tick;
            Kind = kind;
            A = a;
            B = b;
            C = c;
            D = d;
        }

        /// <summary>The tick it happened on.</summary>
        public long Tick { get; }

        /// <summary>What happened.</summary>
        public SimEventKind Kind { get; }

        /// <summary>First argument.</summary>
        public long A { get; }

        /// <summary>Second argument.</summary>
        public long B { get; }

        /// <summary>Third argument.</summary>
        public long C { get; }

        /// <summary>Fourth argument.</summary>
        public long D { get; }
    }
}
