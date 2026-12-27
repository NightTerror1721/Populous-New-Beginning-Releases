using Populous.Core.Identity;

namespace Populous.Simulation.Events
{
    /// <summary>
    /// Typed view of <see cref="SimEventKinds.SelectionGroupShown"/> (plan F6.6, D19): a command group was assigned or
    /// recalled and has members, so the overlay draws its number over them for a moment. Raised by the group commands, so a
    /// replay shows it too. A = tribe (raw), B = group (1 …), C = <see cref="GroupShownKind"/>, D = members.
    /// </summary>
    public static class GroupShownEvent
    {
        /// <summary>The event for <paramref name="group"/> of <paramref name="tribe"/> on <paramref name="tick"/>.</summary>
        public static SimEvent Create(long tick, TribeId tribe, int group, GroupShownKind kind, int members) =>
            new SimEvent(tick, SimEventKinds.SelectionGroupShown, tribe.Raw, group, (long)kind, members);

        /// <summary>The tribe whose group it is.</summary>
        public static TribeId ReadTribe(in SimEvent simEvent) => TribeId.FromRaw((int)simEvent.A);

        /// <summary>The group (1 … the match's command groups).</summary>
        public static int ReadGroup(in SimEvent simEvent) => (int)simEvent.B;

        /// <summary>Assigned or recalled.</summary>
        public static GroupShownKind ReadKind(in SimEvent simEvent) => (GroupShownKind)simEvent.C;

        /// <summary>How many members the group has (assigned) or how many were selected (recalled).</summary>
        public static int ReadMembers(in SimEvent simEvent) => (int)simEvent.D;
    }
}
