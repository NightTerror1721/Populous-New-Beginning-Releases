using Populous.Core.Serialization;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Entities;
using Populous.Simulation.Navigation;
using Populous.Simulation.Orders;
using Populous.Simulation.Selection;

namespace Populous.Simulation.Saving
{
    /// <summary>Save codecs of the small immutable simulation values (plan F17.3): each field by hand.</summary>
    internal static class SavedTypes
    {
        internal static void Add(this StateWriter writer, DefinitionIndex value) => writer.Add(value.Value);

        internal static DefinitionIndex ReadDefinitionIndex(this StateReader reader) => DefinitionIndex.FromInt(reader.ReadUShort());

        internal static void Add(this StateWriter writer, ActivityKind value) => writer.Add(value.Value);

        internal static ActivityKind ReadActivityKind(this StateReader reader) => new ActivityKind(reader.ReadUShort());

        internal static void Add(this StateWriter writer, CommandGroupMask value) => writer.Add(value.Bits);

        internal static CommandGroupMask ReadCommandGroupMask(this StateReader reader) => CommandGroupMask.FromBits(reader.ReadUShort());

        internal static void Add(this StateWriter writer, OrderHandle value)
        {
            writer.Add(value.Index);
            writer.Add(value.Generation);
        }

        internal static OrderHandle ReadOrderHandle(this StateReader reader)
        {
            int index = reader.ReadInt();
            return new OrderHandle(index, reader.ReadInt());
        }

        internal static void Add(this StateWriter writer, PathHandle value)
        {
            writer.Add(value.Index);
            writer.Add(value.Generation);
        }

        internal static PathHandle ReadPathHandle(this StateReader reader)
        {
            int index = reader.ReadInt();
            return new PathHandle(index, reader.ReadInt());
        }

        internal static void Add(this StateWriter writer, RouteRef value)
        {
            writer.Add((byte)value.Layer);
            writer.Add(value.Path);
        }

        internal static RouteRef ReadRouteRef(this StateReader reader)
        {
            sbyte layer = (sbyte)reader.ReadByte();
            return RouteRef.FromSaved(layer, reader.ReadPathHandle());
        }


        internal static void Add(this StateWriter writer, in Populous.Simulation.Terrain.CellRegion value)
        {
            writer.Add(value.Origin.X);
            writer.Add(value.Origin.Z);
            writer.Add(value.Width);
            writer.Add(value.Height);
        }

        /// <summary>Reads a region; width 0 is the empty default region.</summary>
        internal static Populous.Simulation.Terrain.CellRegion ReadCellRegion(this StateReader reader, in Populous.Core.Spatial.MapMetrics metrics)
        {
            int x = reader.ReadInt();
            int z = reader.ReadInt();
            int width = reader.ReadInt();
            int height = reader.ReadInt();
            if (width == 0 && height == 0)
            {
                return default;
            }

            if (width < 1 || height < 1)
            {
                throw new StateFormatException("a region of " + width + "×" + height + " cells");
            }

            return new Populous.Simulation.Terrain.CellRegion(new Populous.Core.Spatial.CellCoord(x, z), width, height, metrics);
        }

        internal static void Add(this StateWriter writer, in Populous.Simulation.Resources.WoodConsumerInfo value)
        {
            writer.Add(value.Id);
            writer.Add(value.Need);
            writer.Add(value.Priority);
            writer.Add(value.Entrance);
            writer.Add(value.DropPoint);
            writer.Add(value.PilesAtDoor);
            writer.Add(value.HandOver);
            writer.Add(value.HandOverInside);
        }

        internal static Populous.Simulation.Resources.WoodConsumerInfo ReadWoodConsumerInfo(this StateReader reader)
        {
            Populous.Core.Identity.EntityId id = reader.ReadEntityId();
            int need = reader.ReadInt();
            int priority = reader.ReadInt();
            Populous.Core.Spatial.WorldCoord entrance = reader.ReadWorldCoord();
            Populous.Core.Spatial.WorldCoord dropPoint = reader.ReadWorldCoord();
            bool pilesAtDoor = reader.ReadBool();
            Populous.Core.Spatial.WorldCoord handOver = reader.ReadWorldCoord();
            bool handOverInside = reader.ReadBool();
            return new Populous.Simulation.Resources.WoodConsumerInfo(id, need, priority, entrance, dropPoint, pilesAtDoor, handOver, handOverInside);
        }

        internal static void Add(this StateWriter writer, in Populous.Simulation.Units.DamageSource value)
        {
            writer.Add(value.Tribe);
            writer.Add(value.By);
            writer.Add(value.Death);
            writer.Add(value.Forced);
        }

        internal static Populous.Simulation.Units.DamageSource ReadDamageSource(this StateReader reader)
        {
            Populous.Core.Identity.TribeId tribe = reader.ReadTribeId();
            Populous.Core.Identity.EntityId by = reader.ReadEntityId();
            int death = reader.ReadInt();
            return new Populous.Simulation.Units.DamageSource(tribe, by, death, reader.ReadBool());
        }

        internal static void Add(this StateWriter writer, in Populous.Simulation.Projectiles.ShotArgs value)
        {
            writer.Add(value.A);
            writer.Add(value.B);
            writer.Add(value.C);
            writer.Add(value.D);
            writer.Add(value.Given);
        }

        internal static Populous.Simulation.Projectiles.ShotArgs ReadShotArgs(this StateReader reader)
        {
            int a = reader.ReadInt();
            int b = reader.ReadInt();
            int c = reader.ReadInt();
            int d = reader.ReadInt();
            return Populous.Simulation.Projectiles.ShotArgs.FromSaved(a, b, c, d, reader.ReadUInt());
        }
    }
}
