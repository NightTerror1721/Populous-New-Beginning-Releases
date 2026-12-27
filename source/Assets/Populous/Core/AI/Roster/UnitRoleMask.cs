using System;
using Populous.Data.Definitions;

namespace Populous.AI.Roster
{
    /// <summary>A set of <see cref="UnitRole"/>s (bit = 1 &lt;&lt; role), the one place the AI groups roles.</summary>
    [Flags]
    public enum UnitRoleMask : ushort
    {
        /// <summary>No role.</summary>
        None = 0,

        /// <summary>Braves.</summary>
        Brave = 1 << (int)UnitRole.Brave,

        /// <summary>Warriors.</summary>
        Warrior = 1 << (int)UnitRole.Warrior,

        /// <summary>Preachers.</summary>
        Preacher = 1 << (int)UnitRole.Preacher,

        /// <summary>Spies.</summary>
        Spy = 1 << (int)UnitRole.Spy,

        /// <summary>Firewarriors.</summary>
        Firewarrior = 1 << (int)UnitRole.Firewarrior,

        /// <summary>The shaman.</summary>
        Shaman = 1 << (int)UnitRole.Shaman,

        /// <summary>Warriors and firewarriors: guards, patrols, probes and escorts.</summary>
        Soldiers = Warrior | Firewarrior,

        /// <summary>Soldiers and preachers: wave and defence units.</summary>
        Fighters = Warrior | Firewarrior | Preacher,
    }
}
