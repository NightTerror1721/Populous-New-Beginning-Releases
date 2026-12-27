namespace Populous.Simulation.Entities
{
    /// <summary>
    /// The one way to change what a unit's animation shows (finding B): <see cref="UnitData.Pose"/> and the tick its clip
    /// starts from always change together. The pose is for the view: the simulation decides with the unit's activity, body
    /// (<see cref="Movement.BodyState"/>) and life (<see cref="Units.UnitLife"/>), never with its pose.
    /// </summary>
    public static class UnitPoses
    {
        /// <summary>Shows <paramref name="pose"/> from <paramref name="tick"/> (its clip starts over).</summary>
        public static void Set(ref UnitData unit, UnitPose pose, long tick)
        {
            unit.Pose = pose;
            unit.PoseSinceTick = tick;
        }

        /// <summary>Starts the current pose's clip over at <paramref name="tick"/>.</summary>
        public static void Restart(ref UnitData unit, long tick) => unit.PoseSinceTick = tick;
    }
}
