using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Loop;
using Populous.Simulation.Resources;
using Populous.Simulation.Spatial;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Worship
{
    /// <summary>
    /// A worship site going down into the ground or coming up out of it (states 12 / 11). It first waits its block's
    /// <c>sinkWait</c> turns (the gargoyle's 128), then each turn: on every world turn that is a multiple of <c>rumbleEvery</c>
    /// it rumbles (<see cref="SiteEvents.Rumble"/>, <see cref="SiteRumble"/>); it moves <c>sinkSpeed</c> units; its height is
    /// the ground plus its offset. Lowered to <c>sinkDepth</c> it is removed (<see cref="SceneryRemoval.Lowered"/>); risen to
    /// the ground it rumbles one last time at full damage and stands.
    /// </summary>
    public static class SiteMotion
    {
        /// <summary>
        /// The trigger <paramref name="trigger"/>'s site is spent: a site scenery alone of its kind on its cell lowers, one
        /// sharing its cell with another is removed at once. Other sites are left.
        /// </summary>
        public static void Spend(World world, int trigger, SimContext context)
        {
            ref SiteRuntime site = ref world.SiteBindings.Runtime(trigger);
            if (site.Site.Kind != EntityKind.Scenery || site.State == SiteState.Lowering)
            {
                return;
            }

            WorshipSiteDefinition rules = WorshipSites.DefinitionOf(world, site.Site);
            if (rules == null || SitesOnCell(world, site.Site) > 1)
            {
                Wood.Remove(world, site.Site, SceneryRemoval.Destroyed, context.Tick, context.Events);
                return;
            }

            Start(ref site, rules, false);
        }

        /// <summary>
        /// Creates the linked scenery <paramref name="template"/> (D7): a worship site is bound to the triggers whose site it is and
        /// comes up out of the ground (state 11, <see cref="SiteState.Rising"/>; <see cref="SiteEvents.StateChanged"/>); other
        /// scenery stands on the ground. None when the pool is full.
        /// </summary>
        public static EntityId SpawnRising(World world, in LevelSceneryTemplate template, TribeId owner)
        {
            WorshipSiteDefinition rules = world.Definitions.Scenery(template.Definition).Worship;
            int ground = new TerrainSampler(world.Map).HeightAt(template.Position);
            int altitude = rules != null ? ground - rules.SinkDepth : ground;
            if (!world.Entities.TryCreateScenery(template.Definition, owner, template.Position, template.Heading, altitude, template.Variant,
                out EntityId id))
            {
                return EntityId.None;
            }

            if (rules == null)
            {
                return id;
            }

            // A site binds one trigger (the first that names it); a copy made while the bound one still stands stays plain scenery.
            SiteBindings sites = world.SiteBindings;
            bool bound = false;
            for (int t = 0; t < sites.Count && !bound; t++)
            {
                if (world.Triggers[t].Source.Site != template.Placement)
                {
                    continue;
                }

                ref SiteRuntime site = ref sites.Runtime(t);
                if (!site.Site.IsNone && world.Entities.Scenery.IsAlive(site.Site))
                {
                    break;
                }

                site.Site = id;
                Start(ref site, rules, true);
                site.Since = world.Tick;
                world.Events?.Emit(new SimEvent(world.Tick, SiteEvents.StateChanged, t, (long)SiteState.Rising, 0, 0));
                bound = true;
            }

            if (!bound)
            {
                // No trigger watches it: nothing moves it, so it stands at once.
                world.Entities.PlaceScenery(id, template.Position, ground, template.Heading, world.Tick);
            }

            return id;
        }

        /// <summary>
        /// Sets <paramref name="site"/> lowering, or rising from its depth when <paramref name="rise"/>. As in the original, a
        /// rising site spent on the way starts lowering from the ground (the setup puts the offset back to 0).
        /// </summary>
        public static void Start(ref SiteRuntime site, WorshipSiteDefinition rules, bool rise)
        {
            site.State = rise ? SiteState.Rising : SiteState.Lowering;
            site.Wait = rules.SinkWait;
            site.Offset = rise ? -rules.SinkDepth : 0;
        }

        /// <summary>
        /// The vault of trigger <paramref name="trigger"/> starts to sink (building state 5: the shaman closing it, or her
        /// sequence broken off); nothing when it already sinks.
        /// </summary>
        public static void SinkVault(World world, int trigger, long tick)
        {
            ref SiteRuntime site = ref world.SiteBindings.Runtime(trigger);
            WorshipSiteDefinition rules = WorshipSites.DefinitionOf(world, site.Site);
            if (rules == null || site.Site.Kind != EntityKind.Building || site.State == SiteState.Lowering)
            {
                return;
            }

            Start(ref site, rules, false);
            site.Door = SiteDoor.Closing;
            site.Since = tick;
            world.Events?.Emit(new SimEvent(tick, SiteEvents.StateChanged, trigger, (long)SiteState.Lowering, 0, 0));
        }

        /// <summary>One turn of a lowering or rising site; true when it has stopped (risen, or removed).</summary>
        public static bool Step(World world, int trigger, SimContext context, List<EntityId> scratch)
        {
            ref SiteRuntime site = ref world.SiteBindings.Runtime(trigger);
            WorshipSiteDefinition rules = WorshipSites.DefinitionOf(world, site.Site);
            if (rules == null)
            {
                return true;
            }

            if (site.Site.Kind == EntityKind.Building)
            {
                return StepVault(world, trigger, ref site, rules, context);
            }

            if (site.Wait > 0)
            {
                site.Wait--;
                Place(world, site.Site, site.Offset, context.Tick);
                return false;
            }

            CellCoord cell = world.Map.Metrics.CellOf(world.Entities.Scenery.Get(site.Site).Transform.Position);
            long turn = context.Tick / world.ActivityTicksPerTurn;
            if (rules.RumbleEvery > 0 && turn % rules.RumbleEvery == 0)
            {
                context.Events.Emit(new SimEvent(context.Tick, SiteEvents.Rumble, trigger, 0, 0, (long)site.Site.Raw)); // 0x9f
                SiteRumble.Run(world, cell, rules.RumbleCells, rules.RumbleDivisor, false, scratch);
            }

            if (site.State == SiteState.Rising)
            {
                site.Offset += rules.SinkSpeed;
                if (site.Offset >= 0)
                {
                    site.Offset = 0;
                    context.Events.Emit(new SimEvent(context.Tick, SiteEvents.Rumble, trigger, 1, 0, 0));
                    SiteRumble.Run(world, cell, rules.RumbleCells, rules.RumbleDivisor, true, scratch);
                    Place(world, site.Site, 0, context.Tick);
                    return true;
                }
            }
            else
            {
                site.Offset -= rules.SinkSpeed;
                if (site.Offset <= -rules.SinkDepth)
                {
                    Wood.Remove(world, site.Site, SceneryRemoval.Lowered, context.Tick, context.Events);
                    return true;
                }
            }

            Place(world, site.Site, site.Offset, context.Tick);
            return false;
        }

        // While the door closes (sinkWait, 40) the vault waits; then it shows itself closed (model 155) and waits closedWait
        // (64) more; then everyone is put out and it goes down −6 a turn (the sound every 32 turns, no rumble), gone below −799
        // (absolute height).
        private static bool StepVault(World world, int trigger, ref SiteRuntime site, WorshipSiteDefinition rules, SimContext context)
        {
            if (site.Door != SiteDoor.Closed && site.Wait <= 1)
            {
                // The door is closed: the second wait (none: out at once, below).
                site.Door = SiteDoor.Closed;
                site.Wait = rules.ClosedWait + 1;
            }

            if (site.Wait > 0)
            {
                if (--site.Wait == 0)
                {
                    Buildings.HutOccupancy.EjectAll(world, site.Site, context.Tick, context.Events);
                }

                return false;
            }

            long turn = context.Tick / world.ActivityTicksPerTurn;
            if (rules.RumbleEvery > 0 && turn % rules.RumbleEvery == 0)
            {
                context.Events.Emit(new SimEvent(context.Tick, SiteEvents.Rumble, trigger, 0, 0, (long)site.Site.Raw)); // 0x9f
            }

            ref BuildingData data = ref world.Entities.Buildings.Get(site.Site);
            int altitude = data.Transform.Altitude - rules.SinkSpeed;
            site.Offset -= rules.SinkSpeed;
            if (altitude <= -rules.SinkDepth)
            {
                Buildings.BuildingSpawner.Remove(world, site.Site, context.Tick, context.Events);
                return true;
            }

            world.Entities.PlaceBuilding(site.Site, data.Transform.Position, altitude, data.Transform.Heading, context.Tick);
            return false;
        }

        private static void Place(World world, EntityId scenery, int offset, long tick)
        {
            ref SceneryData data = ref world.Entities.Scenery.Get(scenery);
            int ground = new TerrainSampler(world.Map).HeightAt(data.Transform.Position);
            if (data.Transform.Altitude != ground + offset)
            {
                world.Entities.PlaceScenery(scenery, data.Transform.Position, ground + offset, data.Transform.Heading, tick);
            }
        }

        // Worship-site scenery on the site's cell (in the original: a head alone on its cell lowers).
        private static int SitesOnCell(World world, EntityId site)
        {
            EntityRegistry entities = world.Entities;
            int index = entities.Metrics.CellIndex(entities.Metrics.CellOf(entities.Scenery.Get(site).Transform.Position));
            int count = 0;
            for (int slot = entities.SceneryIndex.First(index); slot != SpatialIndex.None; slot = entities.SceneryIndex.Next(slot))
            {
                if ((world.Definitions.Scenery(entities.Scenery.AtSlot(slot).Definition).Roles & SceneryRoles.WorshipSite) != 0
                    && !entities.Scenery.IsDestroyRequested(entities.Scenery.IdAt(slot)))
                {
                    count++;
                }
            }

            return count;
        }
    }
}
