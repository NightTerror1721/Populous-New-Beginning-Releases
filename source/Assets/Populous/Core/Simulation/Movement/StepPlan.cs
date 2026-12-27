using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Navigation;

namespace Populous.Simulation.Movement
{
    /// <summary>
    /// One walking mover's turn step worked out off the simulation thread (plan F18.1 P7): the state it was worked out from, the
    /// state it leaves and the side effects to apply on the simulation thread, in the order the step makes them (route requests,
    /// then the move, then the arrival or the failure). Applied only when the mover is still as it was read.
    /// </summary>
    internal struct StepPlan
    {
        /// <summary>The mover the plan is for; <see cref="EntityId.None"/> when the slot has no plan this tick.</summary>
        public EntityId Id;

        /// <summary>The mover's state when the plan was worked out.</summary>
        public MoverState Before;

        /// <summary>Where it stood when the plan was worked out.</summary>
        public WorldCoord Position;

        /// <summary>Its altitude when the plan was worked out.</summary>
        public int Altitude;

        /// <summary>The state the step leaves, before its side effects.</summary>
        public MoverState After;

        /// <summary>Route requests made, in order (<see cref="RequestCount"/> of them).</summary>
        public PathRequestKind Request0;

        /// <summary>The second request.</summary>
        public PathRequestKind Request1;

        /// <summary>The third request.</summary>
        public PathRequestKind Request2;

        /// <summary>How many requests the step made (0 to 3).</summary>
        public byte RequestCount;

        /// <summary>True when the step moved it to <see cref="Next"/>.</summary>
        public bool Moved;

        /// <summary>Where it moved.</summary>
        public WorldCoord Next;

        /// <summary>Its altitude there.</summary>
        public int NextAltitude;

        /// <summary>The ticks the move is drawn over.</summary>
        public byte Span;

        /// <summary>How the step ended.</summary>
        public StepEnd End;

        /// <summary>Adds a route request.</summary>
        public void AddRequest(PathRequestKind kind)
        {
            switch (RequestCount)
            {
                case 0:
                    Request0 = kind;
                    break;
                case 1:
                    Request1 = kind;
                    break;
                default:
                    Request2 = kind;
                    break;
            }

            RequestCount++;
        }

        /// <summary>Request <paramref name="index"/> (0 to <see cref="RequestCount"/> − 1).</summary>
        public readonly PathRequestKind RequestAt(int index) => index == 0 ? Request0 : index == 1 ? Request1 : Request2;
    }
}
