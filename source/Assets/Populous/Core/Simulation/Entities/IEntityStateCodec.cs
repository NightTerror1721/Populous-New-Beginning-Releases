using Populous.Core.Serialization;

namespace Populous.Simulation.Entities
{
    /// <summary>Writes and reads one entity struct for a save (plan F17.3), field by field; a struct so pools call it without boxing.</summary>
    internal interface IEntityStateCodec<T> where T : struct
    {
        void Write(StateWriter writer, in T value);

        void Read(StateReader reader, ref T value);
    }

    internal struct UnitStateCodec : IEntityStateCodec<UnitData>
    {
        public void Write(StateWriter writer, in UnitData value) => value.WriteState(writer);

        public void Read(StateReader reader, ref UnitData value) => value.ReadState(reader);
    }

    internal struct BuildingStateCodec : IEntityStateCodec<BuildingData>
    {
        public void Write(StateWriter writer, in BuildingData value) => value.WriteState(writer);

        public void Read(StateReader reader, ref BuildingData value) => value.ReadState(reader);
    }

    internal struct SceneryStateCodec : IEntityStateCodec<SceneryData>
    {
        public void Write(StateWriter writer, in SceneryData value) => value.WriteState(writer);

        public void Read(StateReader reader, ref SceneryData value) => value.ReadState(reader);
    }

    internal struct VehicleStateCodec : IEntityStateCodec<VehicleData>
    {
        public void Write(StateWriter writer, in VehicleData value) => value.WriteState(writer);

        public void Read(StateReader reader, ref VehicleData value) => value.ReadState(reader);
    }

    internal struct EffectStateCodec : IEntityStateCodec<EffectData>
    {
        public void Write(StateWriter writer, in EffectData value) => value.WriteState(writer);

        public void Read(StateReader reader, ref EffectData value) => value.ReadState(reader);
    }
}
