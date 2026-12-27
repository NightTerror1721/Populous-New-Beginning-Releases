#nullable enable
using Populous.Core.Spatial;
using Populous.Simulation;

namespace Populous.AI.Operations
{
    /// <summary>
    /// Where the boathouse of a tribe with a way on foot goes (<see cref="MilitaryModule.LandsByTheCoast"/>): by the shore its
    /// landings sail from, inside the build radius or not. By the rules of the rest it was hardly ever built there: that shore
    /// is out of the base, or its sea touches no other land and counts as a lake.
    /// </summary>
    public sealed partial class ConstructionModule
    {
        /// <summary>How far from that shore the boathouse may stand, in cells.</summary>
        public const int QuaySiteCells = 9;

        private long _quayTick = -1; // scratch: the tick _quay was worked out at (asked for once a cell looked at)
        private bool _hasQuay;
        private WorldCoord _quay;

        private bool TryQuay(in AiContext context, out WorldCoord quay)
        {
            if (_quayTick != context.Tick)
            {
                _quayTick = context.Tick;
                _hasQuay = MilitaryModule.LandsByTheCoast(context) && _ai.StrategyState.Active
                    && EnemyPlace.TryFind(context, _ai.StrategyState.Target, _ai.Base.Centre, out WorldCoord place)
                    && RoutePlanner.TryCoast(context, HomeLand.Point(context, _ai.Base), place, _ai.StrategyState.Target, out _quay, out _);
            }

            quay = _quay;
            return _hasQuay;
        }
    }
}
