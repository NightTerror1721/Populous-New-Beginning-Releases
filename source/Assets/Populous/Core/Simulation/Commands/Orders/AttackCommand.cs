using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Orders;

namespace Populous.Simulation.Commands.Orders
{
    /// <summary>
    /// Order an attack (plan F11.5; the original's ATTACK_TARGET 28 on a person or a building, ATTACK_AREA 19 on a spot): on
    /// <see cref="Target"/> (an enemy unit or building), or, with none, on everything enemy within <see cref="RadiusCells"/> of
    /// <see cref="Point"/>. To the selection or to listed units.
    /// </summary>
    public struct AttackCommand : ICommand
    {
        /// <summary>The unit or building attacked; none for an area attack.</summary>
        public EntityId Target;

        /// <summary>The attacked spot (an area attack's centre).</summary>
        public WorldCoord Point;

        /// <summary>An area attack's radius, cells (0 for a target).</summary>
        public int RadiusCells;

        /// <summary>Who gets the order.</summary>
        public OrderSubject Subject;

        /// <summary>Order options (queue, force, keep selection).</summary>
        public OrderFlags Flags;

        /// <summary>The units ordered when <see cref="Subject"/> is <see cref="OrderSubject.Listed"/>.</summary>
        public EntityId[] Units;

        /// <summary>How many of <see cref="Units"/> are used.</summary>
        public int Count;

        /// <summary>The selection attacks <paramref name="target"/>.</summary>
        public static AttackCommand ForSelection(EntityId target, WorldCoord point, OrderFlags flags) => new AttackCommand
        {
            Target = target,
            Point = point,
            Subject = OrderSubject.Selection,
            Flags = flags,
        };

        /// <summary>The listed units attack <paramref name="target"/>, or the area of <paramref name="radiusCells"/> around <paramref name="point"/>.</summary>
        public static AttackCommand ForUnits(EntityId target, WorldCoord point, int radiusCells, EntityId[] units, int count,
            OrderFlags flags = OrderFlags.None) => new AttackCommand
        {
            Target = target,
            Point = point,
            RadiusCells = radiusCells,
            Subject = OrderSubject.Listed,
            Flags = flags,
            Units = units,
            Count = count,
        };

        /// <inheritdoc />
        public void Write(ref CommandPayload payload, ref CommandBlobWriter blob)
        {
            payload.A = unchecked((long)Target.Raw);
            payload.B = (long)(byte)Subject | ((long)(byte)Flags << 8) | ((long)(RadiusCells & 0xFF) << 16);
            payload.C = Point.RawX;
            payload.D = Point.RawZ;
            if (Subject == OrderSubject.Listed)
            {
                UnitListBlob.Write(ref blob, Units, Count);
            }
        }

        /// <inheritdoc />
        public void Read(in CommandPayload payload, ReadOnlySpan<byte> blob)
        {
            Target = EntityId.TryFromRaw(unchecked((ulong)payload.A), out EntityId id) ? id : EntityId.None;
            bool corrupt = payload.B < 0 || payload.B > 0xFFFFFF;
            Subject = corrupt ? MoveCommand.InvalidSubject : (OrderSubject)(payload.B & 0xFF);
            Flags = corrupt ? (OrderFlags)byte.MaxValue : (OrderFlags)((payload.B >> 8) & 0xFF);
            RadiusCells = corrupt ? 0 : (int)((payload.B >> 16) & 0xFF);
            bool corruptPoint = payload.C < int.MinValue || payload.C > int.MaxValue || payload.D < int.MinValue || payload.D > int.MaxValue;
            Point = corruptPoint ? WorldCoord.FromRaw(-1, -1) : WorldCoord.FromRaw((int)payload.C, (int)payload.D);
            Units = null;
            Count = 0;
        }
    }
}
