using Populous.AI.Tasks;

namespace Populous.AI.Tactics
{
    /// <summary>
    /// A tactic with <see cref="TacticStepKind.Mission"/> steps: it starts the mission itself (through Military's mission
    /// calls) and hands back the task the runner waits on.
    /// </summary>
    public interface ITacticMission
    {
        /// <summary>
        /// Starts mission <paramref name="mission"/> (the step's <c>Arg</c>) against <paramref name="run"/>'s enemy. False when it
        /// cannot start now (the runner tries again at its next think until the step times out).
        /// </summary>
        bool StartMission(int mission, in AiContext context, in TacticFacts facts, in TacticRun run, out AiTaskId task);
    }
}
