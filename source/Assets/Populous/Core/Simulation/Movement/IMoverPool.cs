using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Movement
{
    /// <summary>
    /// One pool of movers (units or vehicles) as the movement systems see it (plan F7.7): slots, their movement state,
    /// transform and stats, and the one way to move them. Systems never branch on the entity kind.
    /// </summary>
    public interface IMoverPool : IMoverPoolView
    {
        /// <summary>Movement state of the mover in <paramref name="slot"/>.</summary>
        new ref MoverState Mover(int slot);

        /// <summary>Transform of the mover in <paramref name="slot"/> (read it; move with <see cref="Move"/>).</summary>
        new ref EntityTransform Transform(int slot);

        /// <summary>Moves the mover (keeps the previous transform and the spatial index right).</summary>
        void Move(int slot, WorldCoord position, int altitude, Angle heading, long tick);

        /// <summary>Tells the entity it starts or stops moving (units: walking pose; vehicles: travel / stand).</summary>
        void SetMoving(int slot, bool moving, long tick);
    }
}
