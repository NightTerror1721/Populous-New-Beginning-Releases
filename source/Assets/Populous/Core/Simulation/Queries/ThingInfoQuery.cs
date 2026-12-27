using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Buildings;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Statuses;
using Populous.Simulation.Visibility;
using Populous.Simulation.Worship;

namespace Populous.Simulation.Queries
{
    /// <summary>
    /// The numbers of a thing's info popup (the 1.5's rules): which things have one and what each module holds. Pure: reads the
    /// world, writes slot ids into the caller's span. No allocation.
    /// </summary>
    public static class ThingInfoQuery
    {
        /// <summary>Most commands a person's popup lists (the original's 8 order slots).</summary>
        public const int MaxCommands = 8;

        /// <summary>Most worshipper slots a site's popup shows (the 1.5's 50 pray positions).</summary>
        public const int MaxWorshipSlots = 50;

        /// <summary>
        /// The people a building's popup lists (and selects from): the builders of a plan or a construction site, else the
        /// occupants.
        /// </summary>
        public static RosterKind ListedRoster(in BuildingData building) =>
            building.Phase == BuildingPhase.Plan || building.Phase == BuildingPhase.Construction ? RosterKind.Builders : RosterKind.Occupants;

        /// <summary>
        /// Reads the popup of <paramref name="target"/> seen by <paramref name="viewer"/>; false when the thing has none
        /// (a foreign person, a dead thing, scenery without wood).
        /// </summary>
        public static bool TryRead(IWorldView world, EntityId target, TribeId viewer, Span<EntityId> slotIds, out ThingInfo info)
        {
            info = default;
            info.Target = target;
            switch (target.Kind)
            {
                case EntityKind.Unit:
                    return Person(world, target, viewer, ref info);
                case EntityKind.Building:
                    return Building(world, target, viewer, slotIds, ref info);
                case EntityKind.Scenery:
                    return Site(world, target, viewer, slotIds, ref info) || Scenery(world, target, ref info);
                case EntityKind.Vehicle:
                    return Vehicle(world, target, viewer, slotIds, ref info);
                default:
                    return false;
            }
        }

        // Own people only: health bar.
        private static bool Person(IWorldView world, EntityId target, TribeId viewer, ref ThingInfo info)
        {
            if (!world.Entities.Units.TryRead(target, out int slot))
            {
                return false;
            }

            ref readonly UnitData unit = ref world.Entities.Units.Read(slot);
            if (unit.Owner != viewer)
            {
                return false;
            }

            info.Kind = ThingInfoKind.Person;
            info.Owner = unit.Owner;
            info.Own = true;
            info.Health = Math.Max(0, unit.Health);
            info.HealthMax = unit.MaxHealth;
            if (info.HealthMax <= 0)
            {
                info.HealthMax = Math.Max(1, world.Definitions.Unit(unit.Definition).Life);
            }
            info.Commands = Math.Max(1, Math.Min(MaxCommands, world.OrderQueues.Count(slot)));
            return true;
        }

        private static bool Building(IWorldView world, EntityId target, TribeId viewer, Span<EntityId> slotIds, ref ThingInfo info)
        {
            if (!world.Entities.Buildings.TryRead(target, out int slot))
            {
                return false;
            }

            ref readonly BuildingData building = ref world.Entities.Buildings.Read(slot);
            BuildingStats stats = world.Definitions.Building(building.Definition);
            BuildingDefinition definition = stats.Definition;
            info.Owner = building.Owner;
            info.Own = building.Owner == viewer;
            info.Dismantling = building.DismantleMode;
            bool own = info.Own;
            if (building.Phase == BuildingPhase.Plan || building.Phase == BuildingPhase.Construction)
            {
                // A plan: builder slots (own only) and the wood toward its cost. The house and the 1.5's health bar only once
                // the building stands (its first stage), and the house only for its owner.
                info.Kind = ThingInfoKind.Plan;
                info.Slots = own ? Math.Max(1, definition.MaxBuilders) : 0;
                info.Filled = own ? Copy(world.Rosters.Of(slot, ListedRoster(in building)), slotIds) : 0;
                info.Logs = Math.Max(1, stats.WoodCost);
                info.LogsFilled = Math.Min(info.Logs, building.Wood);
                bool standing = building.Phase == BuildingPhase.Construction;
                info.House = own && standing;
                if (standing)
                {
                    Health(stats, in building, ref info);
                }

                return true;
            }

            // The modules come from the definition's info modules (data), not from its id.
            InfoModules modules = definition.Info;
            info.Kind = (modules & InfoModules.Worship) != 0 ? ThingInfoKind.Vault
                : (modules & InfoModules.Prisoners) != 0 ? ThingInfoKind.Prison
                : (modules & InfoModules.TrainingBar) != 0 ? ThingInfoKind.Training
                : (modules & InfoModules.VehicleWood) != 0 ? ThingInfoKind.VehicleHut
                : ThingInfoKind.Building;
            bool shared = (modules & (InfoModules.Worship | InfoModules.Prisoners)) != 0; // anyone's, in full
            info.Slots = (modules & (InfoModules.Occupants | InfoModules.Worship | InfoModules.Prisoners)) != 0 ? Math.Max(1, stats.Room) : 0;
            info.House = own && !stats.Has(BuildingRoles.LevelOnly);
            if ((modules & InfoModules.Worship) != 0)
            {
                // The vault: the worship control of its trigger, like a stone head's; none once it can no longer be worshipped
                // (its trigger spent) or while it sinks.
                info.WorshipMax = 1;
                return Worship(world, target, viewer, slotIds, ref info);
            }
            else
            {
                Health(stats, in building, ref info);
            }

            if (!own && !shared)
            {
                // The 1.5: a foreign building shows its room as empty slots only, but a drum tower who mans it.
                if (stats.Has(BuildingRoles.Garrison) && ShowsGuard(world, viewer, slot, in building))
                {
                    info.Filled = Copy(world.Rosters.Of(slot, RosterKind.Occupants), slotIds);
                }

                return true;
            }

            info.Filled = info.Slots > 0 ? Copy(world.Rosters.Of(slot, RosterKind.Occupants), slotIds) : 0;
            if ((modules & InfoModules.VehicleWood) != 0 && definition.Makes != null
                && world.Definitions.TryFindVehicle(definition.Makes, out DefinitionIndex vehicle))
            {
                info.Logs = Math.Max(1, world.Definitions.Vehicle(vehicle).Definition.WoodCost);
                info.LogsFilled = Math.Min(info.Logs, Math.Max(0, building.VehicleWood));
            }

            if ((modules & InfoModules.UpgradeBar) != 0 && definition.UpgradeTurns > 0)
            {
                info.Upgrade = building.UpgradeProgress;
                info.UpgradeMax = definition.UpgradeTurns;
            }

            if ((modules & InfoModules.TrainingBar) != 0 && building.TrainingWorking)
            {
                info.Train = building.TrainingProgress;
                info.TrainMax = Math.Max(1, building.TrainingNeeded);
            }

            if ((modules & InfoModules.GrowthBar) != 0 && definition.SprogTurns > 0)
            {
                info.Birth = building.SprogCounter;
                info.BirthMax = Math.Max(1, HutGrowth.Threshold(definition.SprogTurns, world.Tribes[building.Owner].GrowthPeople,
                    world.Definitions.Source.Economy.GrowthBands));
            }

            return true;
        }

        // Whether viewer is told who mans another tribe's tower: not under the fog (the popup may outlive the sight of the
        // tower), nor when its first occupant is invisible.
        private static bool ShowsGuard(IWorldView world, TribeId viewer, int slot, in BuildingData building)
        {
            ReadOnlySpan<EntityId> occupants = world.Rosters.Of(slot, RosterKind.Occupants);
            return occupants.Length > 0 && world.Entities.Units.TryRead(occupants[0], out int guard)
                && !world.Entities.Units.Read(guard).Statuses.Has(StatusModifierKind.HiddenFromOthers)
                && world.Visibility.ShowsOf(viewer, building.Owner, building.Transform.Position);
        }

        // A vehicle: empty or carrying one of the viewer's people; passenger slots (capacity) with the riders, and the
        // leave-all button, greyed while the disembark point is not valid.
        private static bool Vehicle(IWorldView world, EntityId target, TribeId viewer, Span<EntityId> slotIds, ref ThingInfo info)
        {
            if (!world.Entities.Vehicles.TryRead(target, out int slot))
            {
                return false;
            }

            ref readonly VehicleData vehicle = ref world.Entities.Vehicles.Read(slot);
            int filled = world.Crew.RidersOf(target, slotIds);
            bool own = false;
            for (int i = 0; i < filled && !own; i++)
            {
                own = world.Entities.Units.TryRead(slotIds[i], out int rider) && world.Entities.Units.Read(rider).Owner == viewer;
            }

            if (vehicle.Riders > 0 && !own)
            {
                return false;
            }

            info.Kind = ThingInfoKind.Vehicle;
            info.Owner = vehicle.Owner;
            info.Own = own;
            info.Slots = Math.Max(1, world.Definitions.Vehicle(vehicle.Definition).Capacity);
            info.Filled = filled;
            info.LeaveButton = true;
            info.LeaveReady = filled > 0 && (vehicle.Flags & Vehicles.VehicleFlags.ValidDisembark) != 0;
            return true;
        }

        /// <summary>
        /// The order queue of person <paramref name="unit"/> as its popup shows it: the current order first, then the queued
        /// ones in order, left to right, up to <see cref="MaxCommands"/>. Returns how many were written; 0 means no orders (the
        /// popup shows the idle icon).
        /// </summary>
        public static int Commands(IWorldView world, EntityId unit, Span<ThingInfoOrder> into)
        {
            if (!world.Entities.Units.TryRead(unit, out int slot))
            {
                return 0;
            }

            int count = Math.Min(Math.Min(MaxCommands, into.Length), world.OrderQueues.Count(slot));
            for (int i = 0; i < count; i++)
            {
                ref readonly Orders.OrderRecord order = ref world.Orders.Get(world.OrderQueues.At(slot, i));
                into[i] = new ThingInfoOrder(order.Kind, IsPile(world, order.Target));
            }

            return count;
        }

        // Whether target is a wood pile (the original's command flag 8: the pile icon instead of the tree's).
        private static bool IsPile(IWorldView world, EntityId target) =>
            world.Entities.Scenery.TryRead(target, out int s)
            && (world.Definitions.Scenery(world.Entities.Scenery.Read(s).Definition).Roles & SceneryRoles.Pile) != 0;

        // The 1.5's building health bar: (limit − damage) / limit.
        private static void Health(BuildingStats stats, in BuildingData building, ref ThingInfo info)
        {
            int limit = stats.Definition.DamageLimit;
            if (limit > 0)
            {
                info.BuildingHealthMax = limit;
                info.BuildingHealth = Math.Max(0, limit - building.DamageMeter);
            }
        }

        // A worship site's control: anyone's site a trigger not spent watches; the totem, obelisk and gargoyle are stone heads
        // with another look.
        private static bool Site(IWorldView world, EntityId target, TribeId viewer, Span<EntityId> slotIds, ref ThingInfo info)
        {
            if (!world.Entities.Scenery.TryRead(target, out int slot)
                || (world.Definitions.Scenery(world.Entities.Scenery.Read(slot).Definition).Roles & SceneryRoles.WorshipSite) == 0)
            {
                return false;
            }

            info.Owner = world.Entities.Scenery.Read(slot).Owner;
            info.Own = info.Owner == viewer;
            return Worship(world, target, viewer, slotIds, ref info); // "with worship control": a trigger not spent watches it
        }

        // The worship control: slots = the trigger's P, filled = the viewer's people counted there (their ids in slot order),
        // red bar = progress / (W · P²) or, while the trigger rests, the rest done (an inactive trigger shows the rest, as the
        // original's). False when the site has no popup (WorshipSites.TryReadout).
        private static bool Worship(IWorldView world, EntityId site, TribeId viewer, Span<EntityId> slotIds, ref ThingInfo info)
        {
            if (!WorshipSites.TryReadout(world, site, viewer, out SiteReadout readout))
            {
                return false;
            }

            info.Kind = site.Kind == EntityKind.Building ? ThingInfoKind.Vault : ThingInfoKind.Worship;
            info.Slots = Math.Max(1, Math.Min(MaxWorshipSlots, readout.Slots));
            info.ShamanSlots = readout.ShamansOnly;
            info.Resting = readout.Resting;
            info.WorshipMax = (int)Math.Min(int.MaxValue, Math.Max(0, readout.BarMax));
            info.Worship = (int)Math.Min(int.MaxValue, Math.Max(0, readout.Bar));
            // Never more than either.
            info.Filled = Math.Min(readout.Filled, WorshipSites.ListWorshippers(world, site, viewer, readout.ShamansOnly, slotIds));
            return true;
        }

        // Trees and piles: the wood of every wood holder on that cell, all logs filled.
        private static bool Scenery(IWorldView world, EntityId target, ref ThingInfo info)
        {
            if (!world.Entities.Scenery.TryRead(target, out int slot))
            {
                return false;
            }

            ref readonly SceneryData item = ref world.Entities.Scenery.Read(slot);
            MapMetrics metrics = world.Map.Metrics;
            CellCoord cell = metrics.CellOf(item.Transform.Position);
            int wood = 0;
            var scenery = world.Entities.Scenery;
            for (int s = world.Entities.FirstSceneryAt(metrics.CellIndex(cell)); s >= 0; s = world.Entities.NextSceneryAt(s))
            {
                if (!scenery.IsAliveSlot(s))
                {
                    continue;
                }

                ref readonly SceneryData other = ref scenery.Read(s);
                if (other.Wood > 0 && (world.Definitions.Scenery(other.Definition).Roles & (SceneryRoles.Tree | SceneryRoles.Pile)) != 0)
                {
                    wood += other.Wood;
                }
            }

            if (wood <= 0)
            {
                return false;
            }

            info.Kind = ThingInfoKind.Scenery;
            info.Owner = item.Owner;
            info.Logs = wood;
            info.LogsFilled = wood;
            return true;
        }

        private static int Copy(ReadOnlySpan<EntityId> ids, Span<EntityId> into)
        {
            int n = Math.Min(ids.Length, into.Length);
            ids.Slice(0, n).CopyTo(into);
            return ids.Length;
        }
    }
}
