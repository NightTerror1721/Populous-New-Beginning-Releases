using Populous.Simulation.Behaviours;
using Populous.Simulation.Entities;
using Populous.Simulation.Movement;

namespace Populous.Presentation.People
{
    /// <summary>
    /// The pose a person is drawn in, read from the simulation (called at every state entry, push, landing and control back):
    /// knocked off its feet first (landing or control back, <see cref="BodyFlags.FlyPose"/>: in the air then
    /// <see cref="UnitPose.Flying"/>, variant 12; on the ground <see cref="UnitPose.Rolling"/>, variant 2, kept through the
    /// flight), carried by a whirlwind (state 24: variant 12, flying), then running in a panic (states 26 RUN_AWAY, 31 ON_FIRE,
    /// <see cref="UnitPose.Fleeing"/>: the flee, burning and held activities), else the pose its behaviour set. Dying wins over
    /// all, but a thrown dying body flies or rolls after a push. Read only; no allocation.
    /// </summary>
    public static class PersonPoses
    {
        /// <summary>
        /// The pose <paramref name="unit"/> is drawn in and the tick its clip starts from (<paramref name="since"/>: the clip
        /// restarts when it is knocked off its feet, its pose changes at a push, it lands or gets control back).
        /// </summary>
        public static UnitPose Drawn(in UnitData unit, out long since)
        {
            since = unit.PoseSinceTick;
            if (unit.Life == Populous.Simulation.Units.UnitLife.Dying)
            {
                // Only a thrown body is pushed while dying.
                if (unit.Movement.BodySinceTick > unit.PoseSinceTick)
                {
                    since = unit.Movement.BodySinceTick;
                    return unit.Movement.IsOffFeet && (unit.Movement.BodyFlags & BodyFlags.FlyPose) != 0 ? UnitPose.Flying : UnitPose.Rolling;
                }

                return unit.Pose;
            }

            if (unit.Movement.IsOffFeet && unit.WadingAshore && unit.Inside.IsNone)
            {
                // Jumping off a vehicle: the get-on row, not the knocked-off fly / roll.
                since = unit.Movement.BodySinceTick;
                return UnitPose.VehicleHop;
            }

            if (unit.Movement.IsOffFeet)
            {
                // A fighter knocked back in its fight keeps the clip its fight gave it after the push: it slides, it does not
                // roll. A later push (a blast) is newer than that clip and rolls it as usual.
                if (unit.Activity.Kind == ActivityKinds.Fight && unit.PoseSinceTick >= unit.Movement.BodySinceTick)
                {
                    return unit.Pose;
                }

                since = unit.Movement.BodySinceTick;
                return (unit.Movement.BodyFlags & BodyFlags.FlyPose) != 0 || unit.Movement.Body == BodyState.Carried ? UnitPose.Flying : UnitPose.Rolling;
            }

            ActivityKind kind = unit.Activity.Kind;
            // Drowning (state 2) takes the same row 26: BRAVE_FLEE 156 … SUPER_FLEE 160, the wild and the shaman walk. Scatter
            // (state 43) runs in the same row.
            if (kind == ActivityKinds.Flee || kind == ActivityKinds.Burning || kind == ActivityKinds.Held || kind == ActivityKinds.Drowning
                || kind == ActivityKinds.Scatter)
            {
                return UnitPose.Fleeing;
            }

            if (unit.InVehicle && unit.HopTicks > 0)
            {
                return UnitPose.VehicleHop; // hopping on: since the boarding
            }

            if (kind == ActivityKinds.Riding && unit.InVehicle && unit.Pose != UnitPose.Shooting)
            {
                // Aboard (in the original: in a vehicle, not in states 11, 14, 41): the paddle row; PersonFrame holds its first
                // frame while the vehicle stands.
                return UnitPose.Riding;
            }

            return unit.Pose;
        }
    }
}
