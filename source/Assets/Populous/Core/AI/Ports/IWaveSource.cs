using Populous.AI.Tactics;
using Populous.AI.Tasks;
using Populous.Core.Identity;

namespace Populous.AI.Ports
{
    /// <summary>What Military asks of the Tactics manager: the waves running tactics want.</summary>
    public interface IWaveSource
    {
        /// <summary>True while some running tactic covers the current target (Military then waits for its waves).</summary>
        bool Covers(in AiContext context);

        /// <summary>The next wave a tactic asks for.</summary>
        bool TryWave(out WaveSpec wave);

        /// <summary>The wave <paramref name="spec"/> left as <paramref name="task"/>.</summary>
        void WaveLaunched(in WaveSpec spec, AiTaskId task, TribeId enemy, long tick);

        /// <summary>A wave or mission task ended.</summary>
        void WaveEnded(in AiTask task, in AiContext context);
    }
}
