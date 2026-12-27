namespace Populous.AI.Trace
{
    /// <summary>One decision and its reason (AI design, module "trace").</summary>
    public readonly struct AiTraceEntry
    {
        /// <summary>Creates an entry.</summary>
        public AiTraceEntry(long tick, AiModuleId module, AiTraceKind kind, uint subject, ushort reason, int a, int b)
        {
            Tick = tick;
            Module = module;
            Kind = kind;
            Subject = subject;
            Reason = reason;
            A = a;
            B = b;
        }

        /// <summary>Simulation tick.</summary>
        public long Tick { get; }

        /// <summary>Module that decided (none = the frame).</summary>
        public AiModuleId Module { get; }

        /// <summary>What happened.</summary>
        public AiTraceKind Kind { get; }

        /// <summary>Subject (task id, module id…).</summary>
        public uint Subject { get; }

        /// <summary>Module-defined reason code.</summary>
        public ushort Reason { get; }

        /// <summary>First number.</summary>
        public int A { get; }

        /// <summary>Second number.</summary>
        public int B { get; }
    }
}
