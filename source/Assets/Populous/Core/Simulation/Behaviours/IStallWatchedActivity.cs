using Populous.Simulation.Entities;

namespace Populous.Simulation.Behaviours
{
    /// <summary>
    /// An activity whose walk is how it gets on (a stop between walks is short), so the stall valve watches it
    /// (<see cref="Populous.Simulation.Units.NavFailed.WatchStall"/>): one standing in the same cell for
    /// <c>behaviour.navFailed.stallTurns</c>, its point still away, is stuck. Activities that stand still on purpose (fights,
    /// spells, captivity, worship, waiting slots…) do not implement it. A new or mod activity that walks opts in here.
    /// </summary>
    public interface IStallWatchedActivity
    {
        /// <summary>True while <paramref name="unit"/> is walking towards its point in this activity (watched for stalls).</summary>
        bool IsWalkingTo(in UnitData unit);
    }
}
