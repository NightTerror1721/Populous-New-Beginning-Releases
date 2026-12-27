using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Data.Definitions;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Behaviours.Activities;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Loop;
using Populous.Simulation.Triggers;

namespace Populous.Simulation.Worship
{
    /// <summary>
    /// Keeps each worship site in step with its trigger (plan F12.5.2, D1), once per turn and before the triggers run: counts
    /// the people of each tribe worshipping at each site (praying or resting at a pray position, or a shaman inside the vault),
    /// spends a trigger whose site is gone, lowers the site of a spent trigger and moves the sites that lower or rise
    /// (<see cref="SiteMotion"/>), and sets each site's state and leading tribe from its trigger (events
    /// <see cref="SiteEvents.StateChanged"/>, <see cref="SiteEvents.WorshipStarted"/>).
    /// </summary>
    public sealed class WorshipSiteSystem : ISimSystem
    {
        /// <summary>System name.</summary>
        public const string SystemName = "worship.sites";

        private readonly World _world;
        private readonly List<EntityId> _scratch = new List<EntityId>(16);

        /// <summary>The system of a world.</summary>
        public WorshipSiteSystem(World world)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
        }

        /// <inheritdoc />
        public string Name => SystemName;

        /// <inheritdoc />
        public void Tick(SimContext context)
        {
            if ((context.Tick % _world.ActivityTicksPerTurn) != 0)
            {
                return;
            }

            SiteBindings sites = _world.SiteBindings;
            if (sites.Count == 0)
            {
                return;
            }

            CountWorshippers(sites);
            bool checkTurn = TriggerPieces.IsCheckTurn(context.Tick / _world.ActivityTicksPerTurn);
            TriggerTable triggers = _world.Triggers;
            for (int i = 0; i < sites.Count; i++)
            {
                ref SiteRuntime site = ref sites.Runtime(i);
                if (site.Site.IsNone || site.State == SiteState.Gone)
                {
                    continue;
                }

                if (!IsAlive(site.Site))
                {
                    ref TriggerState trigger = ref triggers.State(i);
                    if (!trigger.Spent)
                    {
                        // The site and its trigger are one element: without its site the trigger is spent.
                        trigger.Spent = true;
                        trigger.Active = false;
                        context.Events.Emit(new SimEvent(context.Tick, TriggerEvents.Spent, i, 0, 0, 0));
                    }

                    site.Contest = 0; // a site gone is no longer contested: its last worshippers stop looking
                    SetState(ref site, i, SiteState.Gone, context);
                    continue;
                }

                // at 0 the next pick starts again from position 0.
                if (site.SlotReset > 0 && --site.SlotReset == 0)
                {
                    site.NextSlot = 0;
                }

                if (checkTurn)
                {
                    UpdateContest(ref site, sites, i);
                }

                TribeId leader = Leader(sites, i);
                if (!leader.IsNeutral && site.Leader.IsNeutral)
                {
                    context.Events.Emit(new SimEvent(context.Tick, SiteEvents.WorshipStarted, i, leader.Raw, 0, 0));
                }

                if (!leader.IsNeutral)
                {
                    // OnWorshipProgress: the leader's percent, told when it or the leader changes.
                    int percent = WorshipSites.PercentOf(_world, i, leader);
                    if (percent != site.Percent || leader != site.Leader)
                    {
                        site.Percent = percent;
                        context.Events.Emit(new SimEvent(context.Tick, SiteEvents.WorshipProgress, i, leader.Raw, percent, 0));
                    }
                }

                site.Leader = leader;
                ref TriggerState state = ref triggers.State(i);
                if (state.Spent && site.State != SiteState.Lowering)
                {
                    SiteState before = site.State;
                    SiteMotion.Spend(_world, i, context);
                    if (site.State == SiteState.Lowering)
                    {
                        site.State = before;
                        SetState(ref site, i, SiteState.Lowering, context);
                    }
                }

                if (site.State == SiteState.Lowering || site.State == SiteState.Rising)
                {
                    if (!SiteMotion.Step(_world, i, context, _scratch) || site.State == SiteState.Lowering)
                    {
                        continue;
                    }
                }

                SetState(ref site, i, WorshipSites.LookOf(in state, leader), context);
            }
        }

        // One pass over the people: each one worshipping at a bound site counts for its tribe.
        private void CountWorshippers(SiteBindings sites)
        {
            sites.ClearCounts();
            EntityPool<UnitData> units = _world.Entities.Units;
            for (int slot = 0; slot < units.HighWater; slot++)
            {
                if (!units.IsAliveSlot(slot))
                {
                    continue;
                }

                ref UnitData unit = ref units.AtSlot(slot);
                if (unit.Owner.IsNeutral || unit.Life == Units.UnitLife.Dying || unit.Statuses.Has(Statuses.StatusModifierKind.Ghost))
                {
                    continue;
                }

                bool shaman = _world.Definitions.Unit(unit.Definition).Role == UnitRole.Shaman;
                EntityId at = WorshipActivity.CountsAt(in unit);
                if (at.IsNone && WorshipActivity.IsSealed(in unit))
                {
                    at = unit.Activity.Other; // the shaman walking into, inside or out of the vault
                }
                else if (at.IsNone && shaman && unit.InBuilding)
                {
                    at = unit.Inside; // a shaman put in it
                }

                if (at.IsNone)
                {
                    continue;
                }

                int trigger = sites.TriggerOf(at);
                if (trigger >= 0)
                {
                    sites.AddWorshipper(trigger, unit.Owner, shaman);
                }
            }
        }

        private void UpdateContest(ref SiteRuntime site, SiteBindings sites, int trigger)
        {
            if (site.Contest > 0)
            {
                site.Contest--;
                return;
            }

            int tribes = 0;
            for (int t = 1; t <= TribeId.MaxTribes; t++)
            {
                if (sites.Counted(trigger, TribeId.FromRaw(t), false) > 0)
                {
                    tribes++;
                }
            }

            if (tribes > 1)
            {
                WorshipSiteDefinition definition = WorshipSites.DefinitionOf(_world, site.Site);
                site.Contest = definition != null ? definition.ContestChecks : 0;
            }
        }

        // The tribe with the most people counted (ties: the lowest id), or neutral.
        private static TribeId Leader(SiteBindings sites, int trigger)
        {
            int best = 0;
            int bestCount = 0;
            for (int t = 1; t <= TribeId.MaxTribes; t++)
            {
                int n = sites.Counted(trigger, TribeId.FromRaw(t), false);
                if (n > bestCount)
                {
                    best = t;
                    bestCount = n;
                }
            }

            return TribeId.FromRaw(best);
        }

        private bool IsAlive(EntityId site) =>
            site.Kind == EntityKind.Scenery ? _world.Entities.Scenery.IsAlive(site)
            : site.Kind == EntityKind.Building && _world.Entities.Buildings.IsAlive(site);

        private static void SetState(ref SiteRuntime site, int trigger, SiteState state, SimContext context)
        {
            if (site.State == state)
            {
                return;
            }

            site.State = state;
            site.Since = context.Tick;
            context.Events.Emit(new SimEvent(context.Tick, SiteEvents.StateChanged, trigger, (long)state, 0, 0));
        }
    }
}
