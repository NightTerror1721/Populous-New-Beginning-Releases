using Populous.Simulation.Events;

namespace Populous.Simulation.Worship
{
    /// <summary>Events of worship sites (plan F12.5.2).</summary>
    public static class SiteEvents
    {
        /// <summary><c>site.state</c>: A trigger, B the new <see cref="SiteState"/>.</summary>
        public static readonly SimEventKind StateChanged = new SimEventKind(633);

        /// <summary><c>site.worship-started</c>: A trigger, B the tribe now leading the worship (first worshippers after none).</summary>
        public static readonly SimEventKind WorshipStarted = new SimEventKind(634);

        /// <summary>
        /// <c>site.rumble</c>: A trigger, B 1 for the last rumble (a site that has risen), else 0 (one while it moves, every
        /// <c>rumbleEvery</c> turns, with the original's sound 0x9f); D the site's entity while it moves (0 for the last: silent).
        /// </summary>
        public static readonly SimEventKind Rumble = new SimEventKind(635);

        /// <summary>
        /// <c>site.door</c>: A trigger, B 1 when the vault's door starts to open, 0 when it starts to close (C its turns; the
        /// original's morph 154 → 153 / 153 → 155 with sound 0x9f); D the vault's entity (0 when a worship that never opened it
        /// gives up: silent).
        /// </summary>
        public static readonly SimEventKind Door = new SimEventKind(636);

        /// <summary>
        /// <c>site.worship-progress</c>: A trigger, B the leading tribe, C its progress toward the needed worship, 0 … 100. On the
        /// turns the worship is counted, only when the leader or the percent changed (the hook <c>OnWorshipProgress</c>).
        /// </summary>
        public static readonly SimEventKind WorshipProgress = new SimEventKind(637);
    }
}
