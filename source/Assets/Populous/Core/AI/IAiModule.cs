using Populous.AI.Tasks;
using Populous.Core.Hashing;
using Populous.Core.Serialization;
using Populous.Simulation.Events;

namespace Populous.AI
{
    /// <summary>
    /// One module of a tribe's AI (knowledge job, strategist, manager…), one instance per tribe (AI design, module
    /// "frame"). It thinks every <see cref="PeriodTurns"/> AI turns; it creates or cancels tasks and writes the tribe's
    /// shared state, but never gives orders itself (only tasks do). Its state is hashed with the AI and saved with it
    /// (<see cref="ISavedState"/>, by hand, every field that changes during a match; plan F17.3 S.4).
    /// </summary>
    public interface IAiModule : IStateHashable, ISavedState
    {
        /// <summary>Stable id.</summary>
        AiModuleId Id { get; }

        /// <summary>Base period in AI turns (≥ 1), before <c>thinkMultiplier</c>.</summary>
        int PeriodTurns { get; }

        /// <summary>
        /// Sees one event of the current tick, every tick (not only on the tribe's turns), so nothing is missed between
        /// turns. Must be cheap and allocate nothing.
        /// </summary>
        void Observe(in SimEvent simEvent, in AiContext context);

        /// <summary>Its turn: compare the wanted state with reality, create or cancel tasks.</summary>
        void Think(in AiContext context);

        /// <summary>A task this module created has ended (succeeded, failed or cancelled); the task is still readable.</summary>
        void OnTaskEnded(in AiTask task, in AiContext context);
    }
}
