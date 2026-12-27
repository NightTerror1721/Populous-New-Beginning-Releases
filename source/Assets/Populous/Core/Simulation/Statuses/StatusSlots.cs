using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Statuses
{
    /// <summary>
    /// The four status slots of a unit (plan F10.4) and the cached mask of the modifier kinds they carry, so reading "is it
    /// shielded" costs one bit test.
    /// </summary>
    public struct StatusSlots
    {
        /// <summary>Slots a unit has.</summary>
        public const int Capacity = 4;

        /// <summary>Slot 0.</summary>
        public StatusSlot S0;

        /// <summary>Slot 1.</summary>
        public StatusSlot S1;

        /// <summary>Slot 2.</summary>
        public StatusSlot S2;

        /// <summary>Slot 3.</summary>
        public StatusSlot S3;

        /// <summary>Bit per <see cref="StatusModifierKind"/> carried by any slot.</summary>
        public uint Mask;

        /// <summary>True when any slot is set.</summary>
        public bool Any => S0.IsSet || S1.IsSet || S2.IsSet || S3.IsSet;

        /// <summary>True when a modifier of <paramref name="kind"/> is active.</summary>
        public bool Has(StatusModifierKind kind) => (Mask & (1u << (int)kind)) != 0;

        /// <summary>Slot <paramref name="index"/> (0 … 3) of <paramref name="slots"/> by reference.</summary>
        public static ref StatusSlot At(ref StatusSlots slots, int index)
        {
            switch (index)
            {
                case 0:
                    return ref slots.S0;
                case 1:
                    return ref slots.S1;
                case 2:
                    return ref slots.S2;
                default:
                    return ref slots.S3;
            }
        }

        /// <summary>The slot holding <paramref name="status"/>, or −1.</summary>
        public int IndexOf(DefinitionIndex status)
        {
            int raw = status.Value + 1;
            if (S0.StatusPlusOne == raw)
            {
                return 0;
            }

            if (S1.StatusPlusOne == raw)
            {
                return 1;
            }

            if (S2.StatusPlusOne == raw)
            {
                return 2;
            }

            return S3.StatusPlusOne == raw ? 3 : -1;
        }

        /// <summary>Adds the slots to a state hash.</summary>
        public void AppendTo(ref StateHasher hasher)
        {
            if (!Any)
            {
                hasher.Add(0u);
                return;
            }

            hasher.Add(Mask);
            S0.AppendTo(ref hasher);
            S1.AppendTo(ref hasher);
            S2.AppendTo(ref hasher);
            S3.AppendTo(ref hasher);
        }

        /// <summary>Writes every field, in declaration order (plan F17.3; add new fields here and in <see cref="ReadState"/>).</summary>
        internal readonly void WriteState(StateWriter writer)
        {
            S0.WriteState(writer);
            S1.WriteState(writer);
            S2.WriteState(writer);
            S3.WriteState(writer);
            writer.Add(Mask);
        }

        /// <summary>Reads what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            S0.ReadState(reader);
            S1.ReadState(reader);
            S2.ReadState(reader);
            S3.ReadState(reader);
            Mask = reader.ReadUInt();
        }
    }
}
