using Populous.Core.Identity;
using Populous.Data.Definitions;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Orders;
using Populous.Simulation.Statuses;
using Populous.Simulation.Units;

namespace Populous.Simulation.Tribes
{
    /// <summary>
    /// The end check (plans F11.11, F11.12): a tribe in play that had people and has none left is defeated (event 720): its
    /// reincarnation site goes (effect 77 <c>delete-rs-pillars</c>), its flying hunters are left 2 health, its ghosts vanish
    /// and its buildings start to fall apart; its other things live on. Once a tribe was defeated, when the tribes still
    /// standing are all allied with each other (one alone too) they win (event 723): every person of theirs, but the flying
    /// hunters, dances (<see cref="Behaviours.Activities.VictoryDanceActivity"/>) until the match ends. [P] The original's
    /// single-player path (the local player's win and lose, the level's win / lose flags 4 / 2, the lose path that kills the
    /// rest) is the match's to read from these events (F13 / F17). No allocation.
    /// </summary>
    public static class MatchEnd
    {
        /// <summary>Runs the check once (each turn, after the recount).</summary>
        public static void Check(World world, long tick, ISimEventWriter events)
        {
            bool anyDefeated = false;
            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                var tribe = TribeId.FromRaw((byte)raw);
                if (world.Tribes.TryDefeat(tribe))
                {
                    Defeat(world, tribe, tick, events);
                }

                anyDefeated |= world.Tribes[tribe].Defeated;
            }

            if (anyDefeated && AllStandingAllied(world, out int standing) && standing > 0)
            {
                for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
                {
                    var tribe = TribeId.FromRaw((byte)raw);
                    if (world.Tribes.IsStanding(tribe) && world.Tribes.TryWin(tribe))
                    {
                        Win(world, tribe, tick, events);
                    }
                }
            }
        }

        /// <summary>
        /// <paramref name="tribe"/> wins the match at once (plan F19.6 §9.4, <c>win-match</c>; own rule, the original has no
        /// such action): every standing tribe but it (and, with <paramref name="allies"/>, its allies) is defeated with the
        /// usual aftermath, and the next <see cref="Check"/> declares the winners. False when <paramref name="tribe"/> is not
        /// standing (nothing happens).
        /// </summary>
        public static bool WinBy(World world, TribeId tribe, bool allies, long tick, ISimEventWriter events)
        {
            if (!world.Tribes.IsStanding(tribe))
            {
                return false;
            }

            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                var other = TribeId.FromRaw((byte)raw);
                bool friend = other == tribe || (allies && world.Relations.IsAllied(tribe, other));
                if (!friend && world.Tribes.ForceDefeat(other))
                {
                    Defeat(world, other, tick, events);
                }
            }

            return true;
        }

        /// <summary>
        /// The aftermath of <paramref name="tribe"/>'s defeat, already marked by <see cref="TribeEconomy.TryDefeat"/>.
        /// </summary>
        public static void Defeat(World world, TribeId tribe, long tick, ISimEventWriter events)
        {
            bool hadSite = world.Sites.TryGetCentre(tribe, out Populous.Core.Spatial.WorldCoord site);
            world.Sites.Remove(tribe);
            world.Hunters.OnTribeDefeated(tribe);
            Buildings.BuildingDamageSystem.StartDefeatDecay(world, tribe);
            EntityPool<UnitData> units = world.Entities.Units;
            for (int slot = 0; slot < units.HighWater; slot++)
            {
                if (units.IsAliveSlot(slot) && units.AtSlot(slot).Owner == tribe && units.AtSlot(slot).Statuses.Has(StatusModifierKind.Ghost))
                {
                    world.Harm.Kill(units.IdAt(slot), new DamageSource(TribeId.Neutral, EntityId.None, -1));
                }
            }

            events?.Emit(hadSite ? Combat.CombatEvents.Defeated(tick, tribe, site) : Combat.CombatEvents.Defeated(tick, tribe));
        }

        /// <summary>
        /// <paramref name="tribe"/> won: every person of it but the flying hunters, the ghosts, the shaman held in a prison and
        /// the drowning goes into the victory dance (state 41); one in a building comes out first, a rider prays aboard (sub
        /// 7).
        /// </summary>
        public static void Win(World world, TribeId tribe, long tick, ISimEventWriter events)
        {
            EntityPool<UnitData> units = world.Entities.Units;
            for (int slot = 0; slot < units.HighWater; slot++)
            {
                if (!units.IsAliveSlot(slot))
                {
                    continue;
                }

                EntityId id = units.IdAt(slot);
                ref UnitData unit = ref units.AtSlot(slot);
                if (unit.Owner != tribe || units.IsDestroyRequested(id) || unit.Life != UnitLife.Alive
                    || world.Definitions.Unit(unit.Definition).Role == UnitRole.AngelOfDeath || unit.Statuses.Has(StatusModifierKind.Ghost)
                    || OrderIssue.RunsNoCommand(unit.Activity.Kind))
                {
                    continue;
                }

                ActivityContext c = ActivityContext.For(world, id, tick, events);
                ActivityMachine.Change(in c, ref unit, ActivityKinds.VictoryDance, OrderHandle.None, ActivityExit.Replaced);
                world.OrderQueues.Clear(slot); // the dance never ends: nothing would take them up again
            }

            events?.Emit(Combat.CombatEvents.Won(tick, tribe));
        }

        // True when every two tribes still standing are allied both ways; standing = how many stand.
        private static bool AllStandingAllied(World world, out int standing)
        {
            standing = 0;
            for (int a = 1; a <= TribeId.MaxTribes; a++)
            {
                var ta = TribeId.FromRaw((byte)a);
                if (!world.Tribes.IsStanding(ta))
                {
                    continue;
                }

                standing++;
                for (int b = a + 1; b <= TribeId.MaxTribes; b++)
                {
                    var tb = TribeId.FromRaw((byte)b);
                    if (world.Tribes.IsStanding(tb) && (!world.Relations.IsAllied(ta, tb) || !world.Relations.IsAllied(tb, ta)))
                    {
                        return false;
                    }
                }
            }

            return true;
        }
    }
}
