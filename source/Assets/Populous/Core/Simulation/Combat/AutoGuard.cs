using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Behaviours.Activities;
using Populous.Simulation.Entities;
using Populous.Simulation.Guard;
using Populous.Simulation.Orders;
using Populous.Simulation.Spatial;
using Populous.Simulation.Worship;

namespace Populous.Simulation.Combat
{
    /// <summary>
    /// People notice enemies near them (run at the tail of each person's update): every <c>guardEveryTurns</c> turns of its own
    /// (4; preachers 2) an owned person that may look (<see cref="Allowed"/>) scans the square of its guard radius (idle:
    /// <c>guardRadius</c>, under an order: <c>guardRadiusOrder</c>; map elements, so the square reaches radius / 2 cells) for
    /// the first enemy in scan order. A firewarrior's radius grows with its altitude and it takes only what it sees, fighters
    /// included (F11.7). Idle people (no order, <c>wait</c>), preachers and ghosts apart, look for enemy buildings too. A hit
    /// gives it an automatic attack order on the area around its own cell, put in front of its queue (what it was doing waits
    /// behind), shared with the idle people of its type, tribe and activity on the same cell. Guards look only when their
    /// guarded area holds an enemy. Shamans (only after an attack order of the player, the original) do not look yet; people
    /// inside buildings do not look (the drum tower's firewarrior shoots from it: <see cref="TowerGuard"/>).
    /// </summary>
    public static class AutoGuard
    {
        /// <summary>
        /// Runs the check for the unit whose turn this is; true when it set out to attack. The unit's activity may have changed
        /// (a new attack order).
        /// </summary>
        public static bool Check(in ActivityContext c, ref UnitData unit)
        {
            World world = c.World;
            if (unit.Owner.IsNeutral || unit.Life != Populous.Simulation.Units.UnitLife.Alive || !unit.Inside.IsNone || unit.Movement.IsOffFeet)
            {
                return false;
            }

            Populous.Simulation.Definitions.UnitStats definition = world.Definitions.Unit(unit.Definition);
            UnitCombat combat = definition.Combat;
            bool shooter = combat.Has(CombatFlags.Ranged);
            if (combat.GuardEveryTurns <= 0 || c.TurnIndex % combat.GuardEveryTurns != 0 || definition.Role == UnitRole.Shaman
                || (shooter && !RangedAttack.IsShooter(world, in unit)))
            {
                return false;
            }

            if (!Allowed(world, c.Slot, in unit, out bool underOrder))
            {
                return false;
            }

            bool armageddon = world.Armageddon.IsActive;
            int radius = armageddon ? world.Definitions.Source.Armageddon.SearchRadius // fixed 0x13 in the mode
                : underOrder ? combat.GuardRadiusOrder : combat.GuardRadius;
            if (underOrder && !armageddon && unit.Activity.Kind == ActivityKinds.Worship)
            {
                WorshipSiteDefinition worship = WorshipSites.DefinitionOf(world, unit.Activity.Other);
                radius += worship != null ? worship.GuardRadiusBonus : 0;
            }
            if (radius <= 0)
            {
                return false;
            }

            if (shooter && !armageddon)
            {
                radius = RangedAttack.Reach(world, in unit, radius, false); // × its altitude band
            }

            // The radius is in map elements: the scan covers radius / 2 cells around its own.
            int cells = radius >> 1;
            bool canJoin = !combat.Has(CombatFlags.JoinFightSpecial) && combat.MeleeDamage > 0;
            bool preacherOnly = combat.Has(CombatFlags.PreacherOnly);
            MapMetrics metrics = world.Map.Metrics;
            CellCoord cell = metrics.CellOf(unit.Transform.Position);
            AttackOptions look = shooter ? AttackOptions.Shoot : AttackOptions.None;
            bool preaches = combat.Has(CombatFlags.Preaches);
            if (!preaches && !underOrder && unit.Activity.Kind == ActivityKinds.Wait && !unit.Statuses.Has(Statuses.StatusModifierKind.Ghost))
            {
                look |= AttackOptions.Buildings;
            }

            bool seated = preaches && Preaching.IsPreachingSeated(world, c.Id);
            if (seated && unit.Activity.SubTimer > 0)
            {
                return false; // preaching with listeners
            }

            if (!world.AttackTargets.TryFirst(unit.Owner, definition.Role, preacherOnly, canJoin, look, cell, cells, out EntityId target,
                shooter ? c.Id : EntityId.None))
            {
                if (!preaches)
                {
                    return false;
                }

                if (seated)
                {
                    // an own person listening to an enemy sends this preacher after the converter.
                    EntityId converter = Preaching.ConverterOfOwnListener(world, unit.Owner, cell, cells);
                    if (converter.IsNone)
                    {
                        return false;
                    }

                    cell = metrics.CellOf(world.Entities.Units.Get(converter).Transform.Position);
                }
                else
                {
                    // a convertible enemy near an idle preacher → an instant sermon where it stands (CMD 32).
                    return PreachHere(in c, ref unit);
                }
            }

            AttackOptions options = (underOrder ? AttackOptions.None : AttackOptions.FullFights)
                | (target.Kind == EntityKind.Building ? AttackOptions.Buildings : AttackOptions.None);
            radius = Math.Max(1, cells);
            ActivityKind was = unit.Activity.Kind;
            DefinitionIndex type = unit.Definition;
            TribeId tribe = unit.Owner;
            OrderHandle order = world.Orders.Create(OrderRecord.Attack(OrderFlags.Auto, tribe, metrics.CellCenter(cell), EntityId.None, radius, options,
                c.Tick));
            Give(in c, ref unit, order);
            Share(world, c.Id, metrics.CellIndex(cell), type, tribe, was, order, c.Tick, c.Events);
            world.Orders.ReleaseIfUnreferenced(order);
            return true;
        }

        /// <summary>
        /// May the unit look now? Not while fighting, attacking, drowning, burning, fleeing, held, carried by a hunter,
        /// casting, inside or walking into a building; a worshipper only on its way or at a contested site
        /// (<see cref="WorshipMayLook"/>); not under a forced order or an attack order; a guard only when its guarded area
        /// holds an enemy (it then looks as far as an idle person). <paramref name="underOrder"/> tells whether the smaller
        /// radius of a unit carrying out an order applies.
        /// </summary>
        public static bool Allowed(World world, int slot, in UnitData unit, out bool underOrder)
        {
            ActivityKind kind = unit.Activity.Kind;
            OrderHandle current = world.OrderQueues.Current(slot);
            underOrder = !current.IsNone;
            if (!Units.LifeMachine.CanTakeOrders(in unit))
            {
                return false; // the dead take no order, not even their own auto-guard's
            }

            if (kind == ActivityKinds.Fight || kind == ActivityKinds.Attack || kind == ActivityKinds.Drowning || kind == ActivityKinds.Burning
                || kind == ActivityKinds.Flee || kind == ActivityKinds.Held || kind == ActivityKinds.FlyingHunter || kind == ActivityKinds.Cast
                || kind == ActivityKinds.Inside || kind == ActivityKinds.EnterBuilding
                || kind == ActivityKinds.ReturnFire || kind == ActivityKinds.Listen || kind == ActivityKinds.VictoryDance
                || kind == ActivityKinds.Imprisoned)
            {
                return false;
            }

            if (kind == ActivityKinds.Worship && !WorshipMayLook(world, in unit))
            {
                return false;
            }

            if (!underOrder)
            {
                return true;
            }

            OrderRecord order = world.Orders.Get(current);
            if ((order.Flags & OrderFlags.Force) != 0 || order.Kind == OrderKind.Attack)
            {
                return false;
            }

            if (kind == ActivityKinds.Guard)
            {
                // The group's scan found an enemy, the guard leaves its post and runs its own check. It looks as far as an idle
                // person (its ring is its post, not a walk).
                int group = unit.Activity.SubTimer - 1;
                GuardGroups groups = world.GuardGroups;
                underOrder = false;
                return group >= 0 && group < groups.Capacity && groups[group].Active && groups[group].Alerted;
            }

            return true;
        }

        /// <summary>
        /// May a worshipper look (HEAD_PRAY 27)? On its way, while still farther than <c>approachUnits</c> from the site
        /// (substate 0), as any person under an order; from there on (walking to its pray position, praying, resting) only
        /// while the site is contested by 2 or more tribes, so enemy worshippers at one head fight. Never in the vault's
        /// sequence (LIBRARY_PRAY, shamans only).
        /// </summary>
        private static bool WorshipMayLook(World world, in UnitData unit)
        {
            EntityId site = unit.Activity.Other;
            if (site.Kind != EntityKind.Scenery || unit.Activity.Step == WorshipActivity.FailedStep)
            {
                return false;
            }

            if (unit.Activity.Step == WorshipActivity.WalkStep)
            {
                WorshipSiteDefinition definition = WorshipSites.DefinitionOf(world, site);
                if (definition != null && world.Entities.Scenery.IsAlive(site))
                {
                    WorldOffset d = world.Map.Metrics.Offset(unit.Transform.Position, world.Entities.Scenery.Get(site).Transform.Position);
                    long reach = (long)definition.ApproachUnits << WorldCoord.SubUnitBits;
                    if (Math.Abs((long)d.RawX) >= reach || Math.Abs((long)d.RawZ) >= reach)
                    {
                        return true; // not yet within 0x638 on both axes
                    }
                }
            }

            return WorshipSites.IsContested(world, site);
        }

        // AUTO_RELIGIOUS_PREACH (32): a preach order where it stands, in front of its queue, when a convertible enemy is near.
        private static bool PreachHere(in ActivityContext c, ref UnitData unit)
        {
            World world = c.World;
            CellCoord cell = world.Map.Metrics.CellOf(unit.Transform.Position);
            if (!Preaching.ConvertibleNear(world, unit.Owner, cell, world.Definitions.Source.Behaviour.Preach.AutoPreachCells))
            {
                return false;
            }

            OrderHandle order = world.Orders.Create(OrderRecord.Create(OrderKind.Preach, OrderFlags.Auto, unit.Owner, unit.Transform.Position,
                EntityId.None, c.Tick));
            c.World.OrderQueues.PushFront(c.Slot, order);
            ActivityMachine.Change(in c, ref unit, ActivityKinds.Preach, order, ActivityExit.Replaced);
            world.Orders.ReleaseIfUnreferenced(order);
            return true;
        }

        // The order in front of the unit's queue, started now.
        private static void Give(in ActivityContext c, ref UnitData unit, OrderHandle order)
        {
            c.World.OrderQueues.PushFront(c.Slot, order);
            ActivityMachine.Change(in c, ref unit, ActivityKinds.Attack, order, ActivityExit.Replaced);
        }

        // The idle people of the same type, tribe and activity on the cell take the same order.
        private static void Share(World world, EntityId self, int cell, DefinitionIndex type, TribeId tribe, ActivityKind was, OrderHandle order,
            long tick, Events.ISimEventWriter events)
        {
            SpatialIndex index = world.Entities.UnitIndex;
            EntityPool<UnitData> units = world.Entities.Units;
            for (int slot = index.First(cell); slot != SpatialIndex.None; slot = index.Next(slot))
            {
                EntityId id = units.IdAt(slot);
                if (id == self || !units.IsAlive(id))
                {
                    continue;
                }

                ref UnitData other = ref units.Get(id);
                if (other.Owner != tribe || other.Definition != type || other.Activity.Kind != was || !world.OrderQueues.Current(slot).IsNone
                    || other.Life != Populous.Simulation.Units.UnitLife.Alive || !other.Inside.IsNone || other.Movement.IsOffFeet)
                {
                    continue;
                }

                ActivityContext oc = ActivityContext.For(world, id, tick, events);
                Give(in oc, ref other, order);
            }
        }
    }
}
