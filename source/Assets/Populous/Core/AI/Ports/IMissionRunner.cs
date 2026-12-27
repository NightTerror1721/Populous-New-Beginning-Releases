using Populous.AI.Tasks;
using Populous.Core.Identity;

namespace Populous.AI.Ports
{
    /// <summary>What tactics ask of the Military manager: missions.</summary>
    public interface IMissionRunner
    {
        /// <summary>The last mission task started.</summary>
        AiTaskId LastMission { get; }

        /// <summary>Sends <paramref name="spies"/> spies to sabotage <paramref name="building"/>.</summary>
        bool Sabotage(in AiContext context, EntityId building, int spies);
    }
}
