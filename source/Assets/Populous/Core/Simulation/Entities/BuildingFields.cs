using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Mathematics;

namespace Populous.Simulation.Entities
{
    public readonly struct BuildingFields : IEntityFieldHasher<BuildingData>, IEntityAccess<BuildingData>
    {
        /// <inheritdoc />
        public void Append(ref StateHasher hasher, in BuildingData data)
        {
            EntityTransform transform = data.Transform;
            transform.AppendTo(ref hasher);
            hasher.Add((uint)data.Definition.Value);
            hasher.Add((uint)data.Owner.Raw);
            hasher.Add(data.Variant);
            hasher.Add((uint)data.Phase | ((uint)data.Stage << 8) | ((uint)data.TurnSeed << 16) | ((uint)data.SiteNeeds << 24));
            hasher.Add(data.Wood);
            hasher.Add(data.WoodIncoming);
            hasher.Add(data.TargetHeight);
            hasher.Add((uint)data.IdleChecks | (data.NoWood ? 0x100u : 0u) | ((uint)data.OccupantsIncoming << 16));
            hasher.Add(data.SprogCounter);
            hasher.Add(data.UpgradeProgress);
            hasher.Add(data.TrainingNeeded);
            hasher.Add((uint)data.TrainingProgress | (data.TrainingWorking ? 1UL << 32 : 0UL));
            hasher.Add(data.DamageMeter);
            hasher.Add((uint)(data.Uneven ? 1 : 0) | (uint)(data.Doomed ? 2 : 0) | ((uint)data.CollapseCause << 8) | ((uint)(ushort)data.WaterPoints << 16));
            hasher.Add((uint)(ushort)data.CollapseTurns | ((uint)data.WaterGrace << 16));
            hasher.Add((uint)data.RepairDelay | ((uint)IntMath.Bit(data.DismantleMode) << 16) | ((uint)IntMath.Bit(data.OnFire) << 17) | ((uint)IntMath.Bit(data.Repairing) << 18) | ((uint)data.CloseTurns << 24));
            hasher.Add((uint)data.AttackedTurns | ((uint)data.DoorBusyTurns << 8));
            if (data.VehicleWood != 0 || data.VehicleWorkers != 0 || data.VehicleStarted)
            {
                // F12.1.5: only when set
                hasher.Add(0x56485554u ^ (uint)data.VehicleWood ^ ((uint)data.VehicleWorkers << 24) ^ ((uint)IntMath.Bit(data.VehicleStarted) << 23));
            }
        }

        /// <inheritdoc />
        public ref EntityTransform TransformOf(ref BuildingData data) => ref data.Transform;

        /// <inheritdoc />
        public TribeId OwnerOf(in BuildingData data) => data.Owner;

        /// <inheritdoc />
        public bool IsIndexed(in BuildingData data) => true;
    }
}
