using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Presentation.Entities;
using Populous.Simulation;
using Populous.Simulation.Entities;
using Populous.Simulation.Statuses;
using EntityId = Populous.Core.Identity.EntityId;

namespace Populous.Presentation.Effects
{
    /// <summary>Where the units and effects a visual follows are, read from the world (never written).</summary>
    internal static class EffectTargets
    {
        // The swarm's shade of each classic colour and of any other.
        private const int OtherSwarmShade = 2;
        private static readonly int[] SwarmShades = { 2, 2, 4, 2 };

        /// <summary>Where <paramref name="id"/> is (a unit or an effect), or <paramref name="fallback"/> when it is gone.</summary>
        public static WorldCoord PositionOf(IWorldView world, EntityId id, WorldCoord fallback)
        {
            IEntityView entities = world.Entities;
            switch (id.Kind)
            {
                case EntityKind.Unit:
                    return entities.Units.TryRead(id, out int unit) ? entities.Units.Read(unit).Transform.Position : fallback;
                case EntityKind.Effect:
                    return entities.Effects.TryRead(id, out int effect) ? entities.Effects.Read(effect).Transform.Position : fallback;
                default:
                    return fallback;
            }
        }

        /// <summary>How far above the ground the entity a visual comes from stands (0 when on it, or gone: the last value).</summary>
        public static int LiftOf(IWorldView world, EffectDrawContext context, EntityId id, WorldCoord at, int fallback)
        {
            IEntityView entities = world.Entities;
            int altitude;
            switch (id.Kind)
            {
                case EntityKind.Unit when entities.Units.TryRead(id, out int unit):
                    altitude = entities.Units.Read(unit).Transform.Altitude;
                    break;
                case EntityKind.Effect when entities.Effects.TryRead(id, out int effect):
                    altitude = entities.Effects.Read(effect).Transform.Altitude;
                    break;
                default:
                    return fallback;
            }

            return Math.Max(0, altitude - context.Ground.HeightAt(at));
        }

        /// <summary>The raw tribe (0 = neutral) of the unit followed.</summary>
        public static int OwnerOf(IWorldView world, EntityId id) =>
            id.Kind == EntityKind.Unit && world.Entities.Units.TryRead(id, out int unit) ? world.Entities.Units.Read(unit).Owner.Raw : 0;

        /// <summary>
        /// Where the unit or effect followed is drawn: a unit blended from the tick before like its own view (EntityInterpolation),
        /// an effect (moved once a turn, in the turn's first tick) slid from the turn before like the shots.
        /// </summary>
        public static WorldCoord DrawnPosition(IWorldView world, EffectDrawContext context, EntityId id, WorldCoord fallback)
        {
            IEntityView entities = world.Entities;
            EntityTransform t;
            float alpha;
            if (id.Kind == EntityKind.Unit && entities.Units.TryRead(id, out int unit))
            {
                t = entities.Units.Read(unit).Transform;
                if (!EntityInterpolation.IsMovingSpan(in t, world.Tick - 1, context.Alpha, out alpha))
                {
                    return t.Position;
                }
            }
            else if (id.Kind == EntityKind.Effect && entities.Effects.TryRead(id, out int effect))
            {
                t = entities.Effects.Read(effect).Transform;
                if (t.MovedTick != context.TurnTick)
                {
                    return t.Position;
                }

                alpha = context.TurnSlide;
            }
            else
            {
                return fallback;
            }

            int dx = t.Position.UnitsX - t.PreviousPosition.UnitsX;
            int dz = t.Position.UnitsZ - t.PreviousPosition.UnitsZ;
            if (Math.Abs(dx) > MapMetrics.UnitsPerCell || Math.Abs(dz) > MapMetrics.UnitsPerCell)
            {
                return t.Position;
            }

            return WorldCoord.FromUnits(t.PreviousPosition.UnitsX + (int)(dx * alpha), t.PreviousPosition.UnitsZ + (int)(dz * alpha));
        }

        /// <summary>The shield's blink: over the status's last turns, hidden two turns in four.</summary>
        public static bool Blinking(IWorldView world, EntityId unit, int status, int lastTurns, long turn)
        {
            if (status < 0 || unit.Kind != EntityKind.Unit || !world.Entities.Units.TryRead(unit, out int index))
            {
                return false;
            }

            StatusSlots slots = world.Entities.Units.Read(index).Statuses;
            int slot = slots.IndexOf(DefinitionIndex.FromInt(status));
            if (slot < 0)
            {
                return false;
            }

            long left = StatusSlots.At(ref slots, slot).EndTurn - turn;
            return left <= lastTurns && (turn & 2) != 0;
        }

        /// <summary>
        /// The owner's tribe colour of the effect a swarm follows (242, 236, 226 → blue, red, yellow, green shades 2, 2, 4, 2),
        /// or <paramref name="fallback"/>. With <paramref name="palette"/> the owner's colour: a classic colour keeps its
        /// shade, any other takes shade 2; without it the classic colours by tribe.
        /// </summary>
        public static UnityEngine.Color32 OwnerColour(IWorldView world, EntityId target, UnityEngine.Color32 fallback,
            Populous.Data.Appearance.TribePalette palette = null)
        {
            if (target.Kind != EntityKind.Effect || !world.Entities.Effects.TryRead(target, out int slot))
            {
                return fallback;
            }

            TribeId owner = world.Entities.Effects.Read(slot).Owner;
            if (owner.Raw == 0)
            {
                return fallback;
            }

            if (palette != null && palette.TryPlace(owner, SwarmShades, OtherSwarmShade, out uint rgb))
            {
                return new UnityEngine.Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
            }

            switch (owner.Index & 3)
            {
                case 0:
                    return new UnityEngine.Color32(35, 51, 111, 255);
                case 1:
                    return new UnityEngine.Color32(95, 7, 7, 255);
                case 2:
                    return new UnityEngine.Color32(163, 119, 19, 255);
                default:
                    return new UnityEngine.Color32(23, 103, 63, 255);
            }
        }
    }
}
