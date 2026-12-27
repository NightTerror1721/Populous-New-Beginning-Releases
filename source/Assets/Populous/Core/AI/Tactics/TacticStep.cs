using Populous.Core.Serialization;

namespace Populous.AI.Tactics
{
    /// <summary>One step of a <see cref="TacticPlan"/>.</summary>
    public struct TacticStep
    {
        /// <summary>What it does.</summary>
        public TacticStepKind Kind;

        /// <summary>Wave shape, condition or ticks (by kind).</summary>
        public int Arg;

        /// <summary>Ticks the step may wait before the run expires (0 = no limit; a launched wave is not cut).</summary>
        public int Timeout;

        /// <summary>Writes every field, in declaration order (plan F17.3; add new fields here and in <see cref="ReadState"/>).</summary>
        internal readonly void WriteState(StateWriter writer)
        {
            writer.Add((byte)Kind);
            writer.Add(Arg);
            writer.Add(Timeout);
        }

        /// <summary>Reads what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            Kind = (Populous.AI.Tactics.TacticStepKind)reader.ReadByte();
            Arg = reader.ReadInt();
            Timeout = reader.ReadInt();
        }
    }
}
