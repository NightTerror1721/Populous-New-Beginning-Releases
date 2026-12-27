namespace Populous.AI.Trace
{
    /// <summary>
    /// Ring of the last 256 decisions of one tribe's AI, with their reasons (AI design, module "trace"), read by
    /// <c>ai:explain()</c>, the console and the debug overlay. Not hashed and not saved: it never changes a decision.
    /// Off unless something asks for it (<see cref="Enabled"/>), so release games pay nothing.
    /// </summary>
    public sealed class AiTrace
    {
        /// <summary>Entries kept.</summary>
        public const int Capacity = 256;

        private readonly AiTraceEntry[] _entries = new AiTraceEntry[Capacity];
        private int _next;

        /// <summary>Records only while true.</summary>
        public bool Enabled { get; set; }

        /// <summary>Entries held (≤ <see cref="Capacity"/>).</summary>
        public int Count { get; private set; }

        /// <summary>
        /// Entries recorded since the last <see cref="Clear"/>, including those the ring has dropped: a reader that keeps its last
        /// value reads the <c>Recorded - last</c> newest entries (at most <see cref="Capacity"/>), as the self-play league does.
        /// </summary>
        public long Recorded { get; private set; }

        /// <summary>Records one entry (no-op when disabled).</summary>
        public void Record(long tick, AiModuleId module, AiTraceKind kind, uint subject, ushort reason = 0, int a = 0, int b = 0)
        {
            if (!Enabled)
            {
                return;
            }

            _entries[_next] = new AiTraceEntry(tick, module, kind, subject, reason, a, b);
            _next = (_next + 1) % Capacity;
            Recorded++;
            if (Count < Capacity)
            {
                Count++;
            }
        }

        /// <summary>The <paramref name="age"/>-th newest entry (0 = newest, &lt; <see cref="Count"/>).</summary>
        public AiTraceEntry Newest(int age) => _entries[((_next - 1 - age) % Capacity + Capacity) % Capacity];

        /// <summary>Forgets every entry.</summary>
        public void Clear()
        {
            _next = 0;
            Count = 0;
            Recorded = 0;
        }
    }
}
