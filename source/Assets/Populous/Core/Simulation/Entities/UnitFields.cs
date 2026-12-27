using Populous.Core.Hashing;
using Populous.Core.Identity;

namespace Populous.Simulation.Entities
{
    /// <summary>Hashes and reads the transform of <see cref="UnitData"/>.</summary>
    public readonly struct UnitFields : IEntityFieldHasher<UnitData>, IEntityAccess<UnitData>
    {
        /// <inheritdoc />
        public void Append(ref StateHasher hasher, in UnitData data)
        {
            EntityTransform transform = data.Transform;
            transform.AppendTo(ref hasher);
            hasher.Add((uint)data.Definition.Value);
            hasher.Add((uint)data.Owner.Raw);
            hasher.Add(data.Health);
            hasher.Add(data.MaxHealth);
            hasher.Add((uint)data.Pose);
            hasher.Add(data.PoseSinceTick);
            if (data.Pose == UnitPose.Walking)
            {
                // The destination means nothing while standing: leaving it out keeps a stale value from changing the hash.
                hasher.Add(data.Destination.RawX);
                hasher.Add(data.Destination.RawZ);
            }

            // The selection is game state (plan F6, D1): one word for the flag and the 16 group bits.
            hasher.Add((uint)(data.Selected ? 1 : 0) | ((uint)data.Groups.Bits << 1));
            data.Movement.AppendTo(ref hasher);
            data.Activity.AppendTo(ref hasher);
            hasher.Add((uint)data.TurnSeed);
            hasher.Add(data.CarriedWood);
            data.Needs.AppendTo(ref hasher);
            hasher.Add(data.Inside.Raw);
            data.Statuses.AppendTo(ref hasher);
            hasher.Add((uint)data.DeathPlusOne | ((uint)(ushort)data.DyingTurns << 16));
            hasher.Add((uint)data.Killer.Raw | ((uint)data.Life << 8));
            if (data.SmokeTurns != 0)
            {
                // Only while smoking, so the hash of a match without fire is the same as before the field existed.
                hasher.Add(0x534D4F4Bu ^ data.SmokeTurns);
            }

            if (data.ShotRecharge != 0 || !data.ReturnFireAt.IsNone)
            {
                // Only for ranged units that shot or were shot at (the hash of a match without them stays as it was).
                hasher.Add(0x53484F54u ^ data.ShotRecharge);
                hasher.Add(data.ReturnFireAt.Raw);
            }

            if (data.Weak)
            {
                // Only while weak (the hash of a match where nobody is weak stays as it was).
                hasher.Add(0x5745414Bu);
            }

            if (!data.DisguisedAs.IsNeutral)
            {
                // Only for disguised spies (the hash of a match without them stays as it was).
                hasher.Add(0x53505900u ^ data.DisguisedAs.Raw ^ ((uint)data.DisguiseTurns << 8));
            }

            if (data.Inside.Kind == EntityKind.Vehicle)
            {
                // Only for riders (plan F12.1.2): the seat.
                hasher.Add(0x53454154u ^ data.Seat);
            }

            if (data.WadingAshore)
            {
                // Only just after jumping off a vehicle.
                hasher.Add(0x57414445u);
            }

            if (data.HopTicks > 0)
            {
                // Only while hopping on a vehicle.
                hasher.Add(0x484f5000u ^ data.HopTicks);
            }

            if (data.NavFailedCounter != 0)
            {
                // Only while it stands unable to reach its goal.
                hasher.Add(0x4E415646u ^ (ushort)data.NavFailedCounter);
            }

            if (data.NavFailedCell != 0)
            {
                // Only after it stood unable to reach a goal, until it walks out of that cell.
                hasher.Add(0x4E464345u ^ (uint)data.NavFailedCell);
            }

            if (data.StallTurns != 0)
            {
                // Only while it tries to get somewhere and stays in its cell.
                hasher.Add(0x5354414Cu ^ (uint)data.StallCell);
                hasher.Add(data.StallTurns);
            }

            if (data.GoesHome)
            {
                // Only for converted people not sent home yet.
                hasher.Add(0x484F4D45u);
            }

            if (data.IdleDueTurn != 0)
            {
                // Only for those who do something by themselves once they have waited.
                hasher.Add(data.IdleDueTurn);
            }

            if (!data.VehicleOrder.IsNone)
            {
                // Only after it took a vehicle by itself (plan F12.1.4).
                hasher.Add(0x564f5244u ^ (uint)data.VehicleOrder.Index);
                hasher.Add(data.VehicleOrder.Generation);
            }
        }

        /// <inheritdoc />
        public ref EntityTransform TransformOf(ref UnitData data) => ref data.Transform;

        /// <inheritdoc />
        public TribeId OwnerOf(in UnitData data) => data.Owner;

        /// <inheritdoc />
        public bool IsIndexed(in UnitData data) => data.Inside.IsNone || data.Inside.Kind == EntityKind.Vehicle; // riders stay on the map (F12, D3)
    }
}
