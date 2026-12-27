using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Combat;
using Populous.Simulation.Orders;

namespace Populous.Simulation.Tribes
{
    /// <summary>
    /// The shaman's first order of a level (Lua <c>set_players_shaman_initial_command</c>): a shaman on a prison is held there
    /// (her site unmarked, <see cref="Prison.HoldIfOnPrison"/>); any other gets the order to move her site to its own centre
    /// (<see cref="OrderKind.MoveSite"/>): she levitates, the move wave levels it and she shoots the pillars up. Then the level
    /// start switches every tribe's reincarnation on, so a shaman starting in a prison keeps her reincarnation, with her area
    /// unmarked. A reborn shaman gets nothing.
    /// </summary>
    public static class ShamanInitialOrder
    {
        /// <summary>Level start: every tribe's shaman gets her first order, then reincarnation is on for all.</summary>
        public static void AtLevelStart(World world)
        {
            if (world == null)
            {
                throw new ArgumentNullException(nameof(world));
            }

            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                var tribe = TribeId.FromRaw(raw);
                Give(world, tribe);
                world.Sites.SetEnabled(tribe, true);
            }
        }

        /// <summary>
        /// Holds the tribe's shaman in the prison she stands on, or clears her orders and orders her to move the site to its
        /// centre. False when she is held, or there is no shaman, site or reincarnation. A prison start raises
        /// <c>site.switched</c> off then on at tick 0, as the original sets and clears the flag.
        /// </summary>
        public static bool Give(World world, TribeId tribe)
        {
            if (world == null)
            {
                throw new ArgumentNullException(nameof(world));
            }

            EntityId shaman = world.ShamanLife.ShamanOf(tribe);
            if (shaman.IsNone || Prison.HoldIfOnPrison(world, shaman) || !world.Sites.IsEnabled(tribe)
                || !world.Sites.TryGetCentre(tribe, out WorldCoord centre))
            {
                return false;
            }

            world.OrderQueues.Clear(shaman.Index);
            Span<EntityId> listed = stackalloc EntityId[1];
            listed[0] = shaman;
            OrderHandle order = world.Orders.Create(
                OrderRecord.Create(OrderKind.MoveSite, OrderFlags.Auto, tribe, centre, EntityId.None, world.Tick));
            OrderIssue.Issue(world, tribe, OrderSubject.Listed, listed, order, OrderFlags.None, world.Tick, world.Events);
            world.Orders.ReleaseIfUnreferenced(order);
            return true;
        }
    }
}
