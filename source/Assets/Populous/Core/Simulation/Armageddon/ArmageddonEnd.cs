using Populous.Core.Identity;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Orders;

namespace Populous.Simulation.Armageddon
{
    /// <summary>
    /// The end of Armageddon: mode off, each tribe's shaman walks to the arena's centre, everyone still in
    /// <see cref="ActivityKinds.ArmageddonReady"/> goes back to its own activity. Who won is the normal defeat rule.
    /// </summary>
    internal static class ArmageddonEnd
    {
        /// <summary>Sides still standing among the tribes in: a tribe allied to an earlier standing one adds none.</summary>
        internal static int SidesStanding(World world, ArmageddonState state)
        {
            int sides = 0;
            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                var tribe = TribeId.FromRaw(raw);
                if (state.OrderOf(tribe) < 0 || !world.Tribes.IsStanding(tribe))
                {
                    continue;
                }

                bool joined = false;
                for (int other = 1; other < raw && !joined; other++)
                {
                    var o = TribeId.FromRaw(other);
                    joined = state.OrderOf(o) >= 0 && world.Tribes.IsStanding(o) && world.Relations.IsAllied(o, tribe);
                }

                if (!joined)
                {
                    sides++;
                }
            }

            return sides;
        }

        /// <summary>Ends the mode (<paramref name="noPair"/>: the duel found no enemies left).</summary>
        internal static void End(World world, ArmageddonState state, long tick, ISimEventWriter events, bool noPair)
        {
            int sides = SidesStanding(world, state);
            var shamans = new EntityId[TribeId.MaxTribes + 1];
            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                if (state.OrderOf(TribeId.FromRaw(raw)) >= 0)
                {
                    shamans[raw] = world.ShamanLife.ShamanOf(TribeId.FromRaw(raw));
                }
            }

            Populous.Core.Spatial.WorldCoord centre = state.Centre;
            state.End(); // off first: a shaman's activity no longer falls back to armageddon-ready
            EntityPool<UnitData> units = world.Entities.Units;
            for (int slot = 0; slot < units.HighWater; slot++)
            {
                if (!units.IsAliveSlot(slot))
                {
                    continue;
                }

                ref UnitData unit = ref units.AtSlot(slot);
                if (unit.Activity.Kind == ActivityKinds.ArmageddonReady)
                {
                    ActivityContext c = ActivityContext.For(world, units.IdAt(slot), tick, events);
                    ActivityMachine.End(in c, ref unit, ActivityExit.Replaced);
                }
            }

            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                EntityId shaman = shamans[raw];
                if (shaman.IsNone || !units.IsAlive(shaman))
                {
                    continue;
                }

                OrderHandle walk = world.Orders.Create(OrderRecord.Create(OrderKind.Move, OrderFlags.None, TribeId.FromRaw(raw), centre,
                    EntityId.None, tick));
                OrderIssue.IssueOne(world, shaman, ref units.Get(shaman), walk, OrderKind.Move, false, tick, events, out _);
                world.Orders.ReleaseIfUnreferenced(walk);
            }

            events?.Emit(new SimEvent(tick, ArmageddonEvents.Ended, noPair ? 1 : 0, sides, 0, 0));
        }
    }
}
