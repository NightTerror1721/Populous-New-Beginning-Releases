using Populous.AI.Operations;
using Populous.Core.Spatial;

namespace Populous.AI.Ports
{
    /// <summary>What other managers ask of the Terrain manager: land bridges and which terrain uses are possible.</summary>
    public interface ITerrainPlanner
    {
        /// <summary>The cheapest land bridge spell the tribe can charge or holds (−1: none).</summary>
        int BridgeSpell(in AiContext context, ISpellPlanner spells);

        /// <summary>The cheapest spell that raises land out of the sea the tribe can charge or holds (−1: none).</summary>
        int RaiseSpell(in AiContext context, ISpellPlanner spells);

        /// <summary>True if the tribe can have a spell for <paramref name="use"/>.</summary>
        bool CanUse(TerrainUse use, in AiContext context, ISpellPlanner spells);

        /// <summary>True while a bridge towards <paramref name="landmass"/> failed lately.</summary>
        bool IsBridgeFailed(int landmass, long tick);

        /// <summary>Plans a land bridge over map link <paramref name="link"/> towards <paramref name="goal"/>.</summary>
        bool RequestBridge(in AiContext context, int link, WorldCoord goal);

        /// <summary>Plans a land bridge home for a stranded shaman at <paramref name="shaman"/>.</summary>
        bool RequestRescueBridge(in AiContext context, int link, WorldCoord shaman);
    }
}
