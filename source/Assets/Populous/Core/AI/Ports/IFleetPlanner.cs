using Populous.AI.Operations;

namespace Populous.AI.Ports
{
    /// <summary>What other managers ask of the Transport manager: boats and balloons.</summary>
    public interface IFleetPlanner
    {
        /// <summary>Vehicles of <paramref name="mode"/> in service.</summary>
        int Fleet(in AiContext context, AttackMode mode);

        /// <summary>Free seats on vehicles of <paramref name="mode"/> in service.</summary>
        int FreeSeats(in AiContext context, AttackMode mode);

        /// <summary>Passengers one vehicle of <paramref name="mode"/> carries.</summary>
        int PeoplePer(in AiContext context, AttackMode mode);

        /// <summary>Vehicles of <paramref name="mode"/> wanted now.</summary>
        int Target(in AiContext context, AttackMode mode);

        /// <summary>True if vehicles of <paramref name="mode"/> can be had, with the ticks it takes.</summary>
        bool Readiness(in AiContext context, AttackMode mode, bool build, out long ticks);

        /// <summary>Asks for vehicles of <paramref name="mode"/> for <paramref name="people"/> until <paramref name="untilTick"/>.</summary>
        void RequestFleet(AttackMode mode, int people, long untilTick);

        /// <summary>A wave of <paramref name="mode"/> got nobody aboard: no route plans that mode before <paramref name="untilTick"/>.</summary>
        void EmbarkFailed(AttackMode mode, long untilTick);

        /// <summary>True while <paramref name="mode"/> is out of route plans after a failed embark.</summary>
        bool IsEmbarkBlocked(AttackMode mode, long tick);
    }
}
