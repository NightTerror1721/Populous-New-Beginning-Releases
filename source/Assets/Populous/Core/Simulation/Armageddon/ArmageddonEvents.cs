using Populous.Core.Identity;
using Populous.Simulation.Events;

namespace Populous.Simulation.Armageddon
{
    /// <summary>Events of the Armageddon mode (plan F11.5 D12: kinds 740–749).</summary>
    public static class ArmageddonEvents
    {
        /// <summary><c>armageddon.started</c>: A = centre cell index, B = caster tribe, C = tribes in, D = 1 with random armies.</summary>
        public static readonly SimEventKind Started = new SimEventKind(740);

        /// <summary><c>armageddon.phase</c>: A = the new <see cref="ArmageddonPhase"/>.</summary>
        public static readonly SimEventKind Phase = new SimEventKind(741);

        /// <summary><c>armageddon.charge</c>: A = tribes charging, B = 1 when the line-up timed out.</summary>
        public static readonly SimEventKind Charge = new SimEventKind(742);

        /// <summary><c>armageddon.duel-cast</c>: A = caster tribe, B = target shaman, C = spell index.</summary>
        public static readonly SimEventKind DuelCast = new SimEventKind(743);

        /// <summary><c>armageddon.ended</c>: A = 1 when no non-allied pair was left for the duel, B = sides standing.</summary>
        public static readonly SimEventKind Ended = new SimEventKind(744);

        /// <summary>The event's name (<c>armageddon.*</c>), or null when it is not one of these.</summary>
        public static string NameOf(SimEventKind kind)
        {
            switch (kind.Value)
            {
                case 740:
                    return "armageddon.started";
                case 741:
                    return "armageddon.phase";
                case 742:
                    return "armageddon.charge";
                case 743:
                    return "armageddon.duel-cast";
                case 744:
                    return "armageddon.ended";
                default:
                    return null;
            }
        }

        /// <summary>The start event.</summary>
        public static SimEvent StartedEvent(long tick, int centreCell, TribeId caster, int tribes, bool randomArmies) =>
            new SimEvent(tick, Started, centreCell, caster.Raw, tribes, randomArmies ? 1 : 0);

        /// <summary>The phase event.</summary>
        public static SimEvent PhaseEvent(long tick, ArmageddonPhase phase) => new SimEvent(tick, Phase, (int)phase, 0, 0, 0);
    }
}
