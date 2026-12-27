using Populous.AI.Knowledge;
using Populous.AI.MapAnalysis;
using Populous.AI.Tasks;
using Populous.Core.Serialization;
using Populous.Simulation.Pieces;

namespace Populous.AI.Saving
{
    /// <summary>Save codecs of the small immutable AI values (plan F17.3 S.4): each field by hand, in constructor order.</summary>
    internal static class AiSavedTypes
    {
        internal static void Add(this StateWriter writer, AiModuleId value) => writer.Add(value.Value);

        internal static AiModuleId ReadAiModuleId(this StateReader reader) => new AiModuleId(reader.ReadUShort());

        internal static void Add(this StateWriter writer, in KnownEntity value)
        {
            writer.Add(value.Id);
            writer.Add(value.Owner);
            writer.Add(value.Definition);
            writer.Add(value.Position);
            writer.Add(value.SeenTick);
        }

        internal static KnownEntity ReadKnownEntity(this StateReader reader)
        {
            return new KnownEntity(
                reader.ReadEntityId(),
                reader.ReadTribeId(),
                reader.ReadInt(),
                reader.ReadWorldCoord(),
                reader.ReadLong());
        }

        internal static void Add(this StateWriter writer, in RewardPool.Entry value)
        {
            writer.Add((byte)value.Kind);
            writer.Add(value.Definition);
            writer.Add(value.Count);
            writer.Add(value.Trigger);
        }

        internal static RewardPool.Entry ReadRewardEntry(this StateReader reader)
        {
            return new RewardPool.Entry(
                (RewardLookKind)reader.ReadByte(),
                reader.ReadInt(),
                reader.ReadInt(),
                reader.ReadInt());
        }

        internal static void Add(this StateWriter writer, in UnitPower value)
        {
            writer.Add(value.DpsUnits);
            writer.Add(value.DpsBuildings);
            writer.Add(value.Health);
            writer.Add(value.RangeCells);
        }

        internal static UnitPower ReadUnitPower(this StateReader reader)
        {
            return new UnitPower(
                reader.ReadInt(),
                reader.ReadInt(),
                reader.ReadInt(),
                reader.ReadInt());
        }

        internal static void Add(this StateWriter writer, in Approach value)
        {
            writer.Add(value.Enemy);
            writer.Add((int)value.Domain);
            writer.Add(value.Entry);
            writer.Add(value.Choke);
            writer.Add(value.DistanceCells);
        }

        internal static Approach ReadApproach(this StateReader reader)
        {
            return new Approach(
                reader.ReadTribeId(),
                (MoveDomain)reader.ReadInt(),
                reader.ReadWorldCoord(),
                reader.ReadInt(),
                reader.ReadInt());
        }

        internal static void Add(this StateWriter writer, in BuildSpot value)
        {
            writer.Add(value.Building);
            writer.Add(value.Anchor);
            writer.Add(value.Score);
            writer.Add(value.NeedsLevelling);
        }

        internal static BuildSpot ReadBuildSpot(this StateReader reader)
        {
            return new BuildSpot(
                reader.ReadInt(),
                reader.ReadCellCoord(),
                reader.ReadInt(),
                reader.ReadBool());
        }

        internal static void Add(this StateWriter writer, in Choke value)
        {
            writer.Add(value.Landmass);
            writer.Add(value.ComponentA);
            writer.Add(value.ComponentB);
            writer.Add(value.Centre);
            writer.Add(value.WidthCells);
        }

        internal static Choke ReadChoke(this StateReader reader)
        {
            return new Choke(
                reader.ReadInt(),
                reader.ReadInt(),
                reader.ReadInt(),
                reader.ReadWorldCoord(),
                reader.ReadInt());
        }

        internal static void Add(this StateWriter writer, in CoastPoint value)
        {
            writer.Add(value.Landmass);
            writer.Add(value.SeaGroup);
            writer.Add(value.Land);
            writer.Add(value.Water);
        }

        internal static CoastPoint ReadCoastPoint(this StateReader reader)
        {
            return new CoastPoint(
                reader.ReadInt(),
                reader.ReadInt(),
                reader.ReadWorldCoord(),
                reader.ReadWorldCoord());
        }

        internal static void Add(this StateWriter writer, in Landmass value)
        {
            writer.Add(value.Nodes);
            writer.Add(value.Centre);
            writer.Add(value.SeaGroup);
            writer.Add(value.CoastPoints);
            writer.Add(value.Wood);
        }

        internal static Landmass ReadLandmass(this StateReader reader)
        {
            return new Landmass(
                reader.ReadInt(),
                reader.ReadWorldCoord(),
                reader.ReadInt(),
                reader.ReadInt(),
                reader.ReadInt());
        }

        internal static void Add(this StateWriter writer, in ResourceCluster value)
        {
            writer.Add((int)value.Kind);
            writer.Add(value.Centre);
            writer.Add(value.Amount);
            writer.Add(value.Cells);
            writer.Add(value.Landmass);
        }

        internal static ResourceCluster ReadResourceCluster(this StateReader reader)
        {
            return new ResourceCluster(
                (ResourceKind)reader.ReadInt(),
                reader.ReadWorldCoord(),
                reader.ReadInt(),
                reader.ReadInt(),
                reader.ReadInt());
        }

        internal static void Add(this StateWriter writer, in TerrainLink value)
        {
            writer.Add((int)value.Kind);
            writer.Add(value.From);
            writer.Add(value.To);
            writer.Add(value.Cast);
            writer.Add(value.Target);
            writer.Add(value.GapCells);
            writer.Add(value.NeedsTower);
            writer.Add(value.Choke);
        }

        internal static TerrainLink ReadTerrainLink(this StateReader reader)
        {
            return new TerrainLink(
                (TerrainLinkKind)reader.ReadInt(),
                reader.ReadInt(),
                reader.ReadInt(),
                reader.ReadWorldCoord(),
                reader.ReadWorldCoord(),
                reader.ReadInt(),
                reader.ReadBool(),
                reader.ReadInt());
        }

        internal static void Add(this StateWriter writer, AiTaskId value) => writer.Add(value.Value);

        internal static AiTaskId ReadAiTaskId(this StateReader reader) => new AiTaskId(reader.ReadUInt());
    }
}
