using System.Globalization;
using System.Text;
using Populous.Core.Hashing;
using Populous.Simulation;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Entities;

namespace Populous.App.Diagnostics
{
    /// <summary>
    /// One text line per live unit of a world (plan F18.1 P2), to diff two backends at the first tick their units differ:
    /// slot, id, pose, position, altitude, heading, then the hash of the transform, movement, activity, needs and of all
    /// hashed fields. Diagnostics only: allocates.
    /// </summary>
    public static class DeterminismUnitDump
    {
        /// <summary>Appends the header and one line per live unit of <paramref name="world"/> to <paramref name="text"/>.</summary>
        public static void AppendTo(StringBuilder text, IWorldView world)
        {
            text.Append("tick ").Append(world.Tick.ToString(CultureInfo.InvariantCulture))
                .Append(": slot id pose x z altitude heading transform movement activity needs all")
                .Append(" | activity kind step entered timer subtimer target other pointX pointZ order generation sleep-until | turn-seed\n");
            EntityPoolView<UnitData> units = world.Entities.Units;
            for (int slot = 0; slot < units.HighWater; slot++)
            {
                if (!units.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly UnitData unit = ref units.Read(slot);
                EntityTransform transform = unit.Transform;
                var t = new StateHasher(0);
                transform.AppendTo(ref t);
                var m = new StateHasher(0);
                unit.Movement.AppendTo(ref m);
                var a = new StateHasher(0);
                unit.Activity.AppendTo(ref a);
                var n = new StateHasher(0);
                unit.Needs.AppendTo(ref n);
                var all = new StateHasher(0);
                default(UnitFields).Append(ref all, in unit);
                text.Append(slot.ToString(CultureInfo.InvariantCulture)).Append(' ')
                    .Append(units.IdAt(slot).Raw.ToString("x", CultureInfo.InvariantCulture)).Append(' ')
                    .Append(unit.Pose.ToString()).Append(' ')
                    .Append(transform.Position.RawX.ToString(CultureInfo.InvariantCulture)).Append(' ')
                    .Append(transform.Position.RawZ.ToString(CultureInfo.InvariantCulture)).Append(' ')
                    .Append(transform.Altitude.ToString(CultureInfo.InvariantCulture)).Append(' ')
                    .Append(transform.Heading.Steps.ToString(CultureInfo.InvariantCulture)).Append(' ')
                    .Append(Hex(t)).Append(' ').Append(Hex(m)).Append(' ').Append(Hex(a)).Append(' ').Append(Hex(n)).Append(' ')
                    .Append(Hex(all)).Append(" | ");
                UnitActivity act = unit.Activity;
                text.Append(act.Kind.Value.ToString(CultureInfo.InvariantCulture)).Append(' ')
                    .Append(act.Step.ToString(CultureInfo.InvariantCulture)).Append(' ')
                    .Append(act.StepEntered ? '1' : '0').Append(' ')
                    .Append(act.Timer.ToString(CultureInfo.InvariantCulture)).Append(' ')
                    .Append(act.SubTimer.ToString(CultureInfo.InvariantCulture)).Append(' ')
                    .Append(act.Target.Raw.ToString("x", CultureInfo.InvariantCulture)).Append(' ')
                    .Append(act.Other.Raw.ToString("x", CultureInfo.InvariantCulture)).Append(' ')
                    .Append(act.Point.RawX.ToString(CultureInfo.InvariantCulture)).Append(' ')
                    .Append(act.Point.RawZ.ToString(CultureInfo.InvariantCulture)).Append(' ')
                    .Append(act.Order.Index.ToString(CultureInfo.InvariantCulture)).Append(' ')
                    .Append(act.Order.Generation.ToString(CultureInfo.InvariantCulture)).Append(' ')
                    .Append(act.SleepUntilTurn.ToString(CultureInfo.InvariantCulture)).Append(" | ")
                    .Append(unit.TurnSeed.ToString(CultureInfo.InvariantCulture)).Append('\n');
            }
        }

        private static string Hex(in StateHasher hasher) => hasher.Finish().ToString("x8", CultureInfo.InvariantCulture);
    }
}
