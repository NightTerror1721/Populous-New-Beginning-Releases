using System;
using System.Collections.Generic;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Serialization;
using Populous.Data.Definitions;
using Populous.Data.Levels;
using Populous.Simulation.Definitions;

namespace Populous.Simulation.Spells
{
    /// <summary>One tribe's state of one spell.</summary>
    public struct TribeSpellState
    {
        /// <summary>How the tribe has it.</summary>
        public SpellAvailability Availability;

        /// <summary>Normal charges (they recharge).</summary>
        public byte Charges;

        /// <summary>Bonus charges from rewards (they never recharge, D25).</summary>
        public byte BonusCharges;

        /// <summary>Mana toward the next charge.</summary>
        public int Progress;

        /// <summary>The player stopped its charging.</summary>
        public bool Paused;

        /// <summary>Casts so far.</summary>
        public int CastCount;

        /// <summary>Every shot held: normal plus bonus charges.</summary>
        public readonly int Shots => Charges + BonusCharges;

        /// <summary>
        /// Whether the spell holds all its shots, however they came (charged or rewarded): a full spell does not charge (the
        /// original keeps one shot count per spell, charged and given alike).
        /// </summary>
        public readonly bool IsFull(int maxCharges) => Shots >= maxCharges;

        /// <summary>Adds the state to a hash.</summary>
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add((uint)Availability | ((uint)Charges << 8) | ((uint)BonusCharges << 16) | ((uint)IntMath.Bit(Paused) << 24));
            hasher.Add(Progress);
            hasher.Add(CastCount);
        }

        /// <summary>Writes every field, in declaration order (plan F17.3; add new fields here and in <see cref="ReadState"/>).</summary>
        internal readonly void WriteState(StateWriter writer)
        {
            writer.Add((byte)Availability);
            writer.Add(Charges);
            writer.Add(BonusCharges);
            writer.Add(Progress);
            writer.Add(Paused);
            writer.Add(CastCount);
        }

        /// <summary>Reads what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            Availability = (Populous.Simulation.Spells.SpellAvailability)reader.ReadByte();
            Charges = reader.ReadByte();
            BonusCharges = reader.ReadByte();
            Progress = reader.ReadInt();
            Paused = reader.ReadBool();
            CastCount = reader.ReadInt();
        }
    }
}
