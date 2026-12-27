using System;
using System.Collections.Generic;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Data.Levels;
using Populous.Simulation.Effects;
using Populous.Simulation.Pieces;
using Populous.Simulation.Worship;

namespace Populous.Simulation.Triggers
{
    /// <summary>The run-time state of a trigger (hashed).</summary>
    public struct TriggerState
    {
        /// <summary>Watching.</summary>
        public bool Active;

        /// <summary>Gone (uses spent).</summary>
        public bool Spent;

        /// <summary>Fire at the next check, whatever the conditions (a link or script activated it).</summary>
        public bool Forced;

        /// <summary>The growth gate was applied.</summary>
        public bool Grown;

        /// <summary>Fires left (0 = unlimited).</summary>
        public int UsesLeft;

        /// <summary>Turns of rest left.</summary>
        public int Cooldown;

        /// <summary>Turns left of the delay between met and fire (−1 = no fire pending; −2 = met at a vault, held for its worshipper).</summary>
        public int Delay;

        /// <summary>The tribe that met it (pending fire) or last fired it.</summary>
        public TribeId Tribe;

        /// <summary>Turns watched since it became active.</summary>
        public int Turns;

        /// <summary>The reward preview over its site, or none.</summary>
        public EntityId Preview;

        /// <summary>Adds the state to a hash.</summary>
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add((uint)(IntMath.Bit(Active) | (IntMath.Bit(Spent) << 1) | (IntMath.Bit(Forced) << 2) | (IntMath.Bit(Grown) << 3)) | ((uint)Tribe.Raw << 8));
            hasher.Add(UsesLeft);
            hasher.Add(Cooldown);
            hasher.Add(Delay);
            hasher.Add(Turns);
            hasher.Add(Preview.Raw);
        }

        /// <summary>Writes every field, in declaration order (plan F17.3; add new fields here and in <see cref="ReadState"/>).</summary>
        internal readonly void WriteState(StateWriter writer)
        {
            writer.Add(Active);
            writer.Add(Spent);
            writer.Add(Forced);
            writer.Add(Grown);
            writer.Add(UsesLeft);
            writer.Add(Cooldown);
            writer.Add(Delay);
            writer.Add(Tribe);
            writer.Add(Turns);
            writer.Add(Preview);
        }

        /// <summary>Reads what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            Active = reader.ReadBool();
            Spent = reader.ReadBool();
            Forced = reader.ReadBool();
            Grown = reader.ReadBool();
            UsesLeft = reader.ReadInt();
            Cooldown = reader.ReadInt();
            Delay = reader.ReadInt();
            Tribe = reader.ReadTribeId();
            Turns = reader.ReadInt();
            Preview = reader.ReadEntityId();
        }
    }
}
