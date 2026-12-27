using System;
using Populous.Core.Identity;
using Populous.Data.Definitions;
using Populous.Simulation.Commands.Selection;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Orders;

namespace Populous.Simulation.Commands.Orders
{
    /// <summary>
    /// The selection (or listed units) worships at a site (plan F10.7): a stone head, totem, obelisk or gargoyle (scenery with
    /// the worship-site role) or the vault of knowledge. Each unit walks to a free pray position in front of the site and prays
    /// while the order lasts.
    /// </summary>
    public struct WorshipCommand : ICommand
    {
        /// <summary>The site.</summary>
        public EntityId Site;

        /// <summary>Who.</summary>
        public OrderSubject Subject;

        /// <summary>Order flags.</summary>
        public OrderFlags Flags;

        /// <summary>Listed subject: the caller's buffer of ids (submit side only).</summary>
        public EntityId[] Units;

        /// <summary>Listed subject: how many ids of <see cref="Units"/> to send.</summary>
        public int Count;

        /// <summary>The selection worships at <paramref name="site"/>.</summary>
        public static WorshipCommand ForSelection(EntityId site, OrderFlags flags) => new WorshipCommand { Site = site, Subject = OrderSubject.Selection, Flags = flags };

        /// <summary>The first <paramref name="count"/> ids of <paramref name="units"/> worship at <paramref name="site"/> (the AI, scripts).</summary>
        public static WorshipCommand ForUnits(EntityId site, EntityId[] units, int count, OrderFlags flags = OrderFlags.None) =>
            new WorshipCommand { Site = site, Subject = OrderSubject.Listed, Flags = flags, Units = units, Count = count };

        /// <inheritdoc />
        public void Write(ref CommandPayload payload, ref CommandBlobWriter blob)
        {
            payload.A = unchecked((long)Site.Raw);
            payload.B = (long)(byte)Subject | ((long)(byte)Flags << 8);
            if (Subject == OrderSubject.Listed)
            {
                UnitListBlob.Write(ref blob, Units, Count);
            }
        }

        /// <inheritdoc />
        public void Read(in CommandPayload payload, ReadOnlySpan<byte> blob)
        {
            Site = EntityId.TryFromRaw(unchecked((ulong)payload.A), out EntityId id) ? id : EntityId.None;
            bool corrupt = payload.B < 0 || payload.B > 0xFFFF;
            Subject = corrupt ? MoveCommand.InvalidSubject : (OrderSubject)(payload.B & 0xFF);
            Flags = corrupt ? (OrderFlags)byte.MaxValue : (OrderFlags)((payload.B >> 8) & 0xFF);
            Units = null;
            Count = 0;
        }

        /// <summary>
        /// True when <paramref name="site"/> may be worshipped now (as the pointer's): a site whose trigger is not spent (its
        /// last use given) and that is not going down. Its worshippers stop once it is not (scenery; a shaman in the vault
        /// finishes its sequence).
        /// </summary>
        public static bool IsOpen(World world, EntityId site)
        {
            if (!IsSite(world, site))
            {
                return false;
            }

            int trigger = world.SiteBindings.TriggerOf(site);
            Populous.Simulation.Worship.SiteState state = world.SiteBindings.Runtime(trigger).State;
            return !world.Triggers.State(trigger).Spent && state != Populous.Simulation.Worship.SiteState.Lowering
                && state != Populous.Simulation.Worship.SiteState.Gone;
        }

        /// <summary>
        /// True when <paramref name="site"/> is a live worship site (worship-site scenery or the vault) bound to a trigger (plan
        /// F12.5, D1: a site without a trigger is only scenery).
        /// </summary>
        public static bool IsSite(World world, EntityId site)
        {
            if (world.SiteBindings.TriggerOf(site) < 0)
            {
                return false;
            }

            if (site.Kind == EntityKind.Scenery && world.Entities.Scenery.IsAlive(site))
            {
                return (world.Definitions.Scenery(world.Entities.Scenery.Get(site).Definition).Roles & SceneryRoles.WorshipSite) != 0;
            }

            return site.Kind == EntityKind.Building && world.Entities.Buildings.IsAlive(site)
                && world.Definitions.Building(world.Entities.Buildings.Get(site).Definition).Definition.Has(Populous.Data.Definitions.BuildingRoles.WorshipSite);
        }
    }
}
