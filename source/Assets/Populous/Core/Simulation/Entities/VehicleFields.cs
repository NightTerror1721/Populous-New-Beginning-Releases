using Populous.Core.Hashing;
using Populous.Core.Identity;

namespace Populous.Simulation.Entities
{
    /// <summary>Field hasher and accessor of <see cref="VehicleData"/>.</summary>
    public readonly struct VehicleFields : IEntityFieldHasher<VehicleData>, IEntityAccess<VehicleData>
    {
        /// <inheritdoc />
        public void Append(ref StateHasher hasher, in VehicleData data)
        {
            EntityTransform transform = data.Transform;
            transform.AppendTo(ref hasher);
            hasher.Add((uint)data.Definition.Value);
            hasher.Add((uint)data.Owner.Raw);
            hasher.Add(data.Health);
            if (data.Riders != 0 || data.Flags != Vehicles.VehicleFlags.None || data.BoardTicks != 0)
            {
                // Only for a vehicle that has carried someone (plan F12.1.2).
                hasher.Add(0x43524557u ^ (uint)(data.Riders | ((int)data.Flags << 8) | (data.BoardTicks << 16)));
            }
            data.Movement.AppendTo(ref hasher);
            data.Motion.AppendTo(ref hasher);
        }

        /// <inheritdoc />
        public ref EntityTransform TransformOf(ref VehicleData data) => ref data.Transform;

        /// <inheritdoc />
        public TribeId OwnerOf(in VehicleData data) => data.Owner;

        /// <inheritdoc />
        public bool IsIndexed(in VehicleData data) => true;
    }
}
