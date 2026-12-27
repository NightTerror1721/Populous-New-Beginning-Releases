using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Simulation.Navigation;

namespace Populous.Simulation.Movement
{
    /// <summary>The walking groups of people, read only (what presentation, UI and the console see of <see cref="Formations"/>).</summary>
    public interface IFormationsView
    {
        /// <inheritdoc cref="Formations.Spacing"/>
        int Spacing { get; }

        /// <inheritdoc cref="Formations.Columns"/>
        int Columns { get; }

        /// <inheritdoc cref="Formations.HighWater"/>
        int HighWater { get; }

        /// <inheritdoc cref="Formations.IsAlive"/>
        bool IsAlive(int f);

        /// <inheritdoc cref="Formations.IsActive"/>
        bool IsActive(int f);

        /// <inheritdoc cref="Formations.MemberAt"/>
        EntityId MemberAt(int f, int place);

        /// <inheritdoc cref="Formations.Position"/>
        WorldCoord Position(int f);

        /// <inheritdoc cref="Formations.Goal"/>
        WorldCoord Goal(int f);

        /// <inheritdoc cref="Formations.Heading"/>
        Angle Heading(int f);

        /// <inheritdoc cref="Formations.Pace"/>
        int Pace(int f);

        /// <inheritdoc cref="Formations.FormAt"/>
        long FormAt(int f);

        /// <inheritdoc cref="Formations.IsWedge"/>
        bool IsWedge(int f);

        /// <inheritdoc cref="Formations.Route"/>
        RouteRef Route(int f);

        /// <inheritdoc cref="Formations.Waypoint"/>
        int Waypoint(int f);

        /// <inheritdoc cref="Formations.LayoutTurns"/>
        int LayoutTurns(int f);

        /// <inheritdoc cref="Formations.CountOf"/>
        int CountOf(int f);

        /// <inheritdoc cref="Formations.PlaceOffset"/>
        void PlaceOffset(int f, int place, out int x, out int z);

        /// <inheritdoc cref="Formations.PlaceOf"/>
        WorldCoord PlaceOf(int f, int place, in MapMetrics map);
    }
}
