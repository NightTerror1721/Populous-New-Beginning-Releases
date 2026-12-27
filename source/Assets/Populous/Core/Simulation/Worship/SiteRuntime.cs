using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;

namespace Populous.Simulation.Worship
{
    /// <summary>The run-time state of the worship site bound to a trigger (plan F12.5.2; hashed).</summary>
    public struct SiteRuntime
    {
        /// <summary>The site (scenery or the vault), or none.</summary>
        public EntityId Site;

        /// <summary>What it shows.</summary>
        public SiteState State;

        /// <summary>Tick the state began.</summary>
        public long Since;

        /// <summary>The pray position the next worshipper tries first.</summary>
        public int NextSlot;

        /// <summary>Turns left before <see cref="NextSlot"/> goes back to 0; 0 = not counting.</summary>
        public int SlotReset;

        /// <summary>The tribe with the most people counted this turn (ties: the lowest id), or neutral.</summary>
        public TribeId Leader;

        /// <summary>While it lowers or rises: its height below the ground, world units (0 … −depth).</summary>
        public int Offset;

        /// <summary>While it lowers or rises: turns it still waits before it moves (the gargoyle's 128), shaking once
        /// 0.</summary>
        public int Wait;

        /// <summary>A vault's door (<see cref="SiteDoor"/>); always shut for scenery.</summary>
        public SiteDoor Door;

        /// <summary>The leader's worship progress last told (<see cref="SiteEvents.WorshipProgress"/>), 0 … 100.</summary>
        public int Percent;

        /// <summary>
        /// Checks left while the site counts as contested (people of 2 or more tribes counted at it; set to
        /// <c>contestChecks</c> and counted down every 4th turn). Its worshippers look for enemies while it is above
        /// <c>contestOpenAbove</c> (<see cref="WorshipSites.IsContested"/>).
        /// </summary>
        public int Contest;

        /// <summary>Adds the state to a hash.</summary>
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(Site.Raw);
            hasher.Add((uint)State | ((uint)Leader.Raw << 8) | ((uint)NextSlot << 16) | ((uint)Door << 28));
            hasher.Add(Since);
            hasher.Add(Offset);
            hasher.Add(Wait);
            hasher.Add(Percent);
            hasher.Add(SlotReset);
            hasher.Add(Contest);
        }

        /// <summary>Writes every field, in declaration order (plan F17.3; add new fields here and in <see cref="ReadState"/>).</summary>
        internal readonly void WriteState(StateWriter writer)
        {
            writer.Add(Site);
            writer.Add((byte)State);
            writer.Add(Since);
            writer.Add(NextSlot);
            writer.Add(SlotReset);
            writer.Add(Leader);
            writer.Add(Offset);
            writer.Add(Wait);
            writer.Add((byte)Door);
            writer.Add(Percent);
            writer.Add(Contest);
        }

        /// <summary>Reads what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            Site = reader.ReadEntityId();
            State = (Populous.Simulation.Worship.SiteState)reader.ReadByte();
            Since = reader.ReadLong();
            NextSlot = reader.ReadInt();
            SlotReset = reader.ReadInt();
            Leader = reader.ReadTribeId();
            Offset = reader.ReadInt();
            Wait = reader.ReadInt();
            Door = (Populous.Simulation.Worship.SiteDoor)reader.ReadByte();
            Percent = reader.ReadInt();
            Contest = reader.ReadInt();
        }
    }
}
