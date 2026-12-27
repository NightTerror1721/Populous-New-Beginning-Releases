using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;

namespace Populous.Simulation.Resources
{
    /// <summary>
    /// Wood moves between trees, piles, carriers and consumers in whole units. A tree or pile taken (or eaten) down to 0 is
    /// removed with <c>scenery.removed</c>; a tree with a dormant time leaves a regrowth. No allocation.
    /// </summary>
    public static class Wood
    {
        /// <summary>
        /// Moves min(<paramref name="units"/>, the source's wood, the carrier's room) from <paramref name="source"/> to the
        /// carrier; emits <c>wood.taken</c>; a source left at 0 is removed. Returns the units taken.
        /// </summary>
        public static int Take(World world, EntityId source, EntityId carrierId, ref UnitData carrier, int units, long tick, ISimEventWriter events) =>
            Take(world, source, carrierId, ref carrier, units, false, tick, events);

        /// <summary>
        /// <see cref="Take(World, EntityId, EntityId, ref UnitData, int, long, ISimEventWriter)"/>; with
        /// <paramref name="keepLast"/> a tree keeps its last unit (<see cref="Spare"/>).
        /// </summary>
        public static int Take(World world, EntityId source, EntityId carrierId, ref UnitData carrier, int units, bool keepLast, long tick,
            ISimEventWriter events) => Take(world, source, carrierId, ref carrier, units, keepLast ? 1 : 0, tick, events);

        /// <summary>
        /// <see cref="Take(World, EntityId, EntityId, ref UnitData, int, long, ISimEventWriter)"/>; a tree keeps
        /// <paramref name="keep"/> units (<see cref="Spare(World, in SceneryData, int)"/>).
        /// </summary>
        public static int Take(World world, EntityId source, EntityId carrierId, ref UnitData carrier, int units, int keep, long tick,
            ISimEventWriter events)
        {
            EntityPool<SceneryData> scenery = world.Entities.Scenery;
            if (source.Kind != EntityKind.Scenery || !scenery.IsAlive(source) || scenery.IsDestroyRequested(source) || units <= 0)
            {
                return 0;
            }

            int room = Math.Max(0, world.Definitions.Unit(carrier.Definition).WoodCarry - carrier.CarriedWood);
            ref SceneryData item = ref scenery.Get(source);
            int taken = Math.Min(Math.Min(units, Spare(world, in item, keep)), room);
            if (taken <= 0)
            {
                return 0;
            }

            item.Wood -= taken;
            carrier.CarriedWood += taken;
            events?.Emit(WoodEvents.Taken(tick, carrierId, source, taken));
            if (item.Wood <= 0)
            {
                Remove(world, source, SceneryRemoval.Depleted, tick, events);
            }

            return taken;
        }

        /// <summary>The wood a gatherer may take from <paramref name="item"/>: all of it, less the last unit of a tree with <paramref name="keepLast"/>.</summary>
        public static int Spare(World world, in SceneryData item, bool keepLast) => Spare(world, in item, keepLast ? 1 : 0);

        /// <summary>The wood a gatherer may take from <paramref name="item"/>: all of it, less <paramref name="keep"/> units of a tree (it keeps regrowing).</summary>
        public static int Spare(World world, in SceneryData item, int keep)
        {
            bool tree = (world.Definitions.Scenery(item.Definition).Roles & SceneryRoles.Tree) != 0;
            return keep > 0 && tree ? Math.Max(0, item.Wood - keep) : item.Wood;
        }

        /// <summary>
        /// Units the gatherers of <paramref name="tribe"/> leave on every tree (<see cref="Tribes.TribeEconomyState.WoodKeep"/>,
        /// at least 1 with <paramref name="keepLast"/>); 0 = they fell it, as the original.
        /// </summary>
        public static int KeepOf(World world, TribeId tribe, bool keepLast)
        {
            int keep = world.Tribes[tribe].WoodKeep;
            return keepLast ? Math.Max(1, keep) : keep;
        }

        /// <summary>
        /// <see cref="IsFree"/>, counting only the wood <see cref="Spare"/> leaves to take: a tree down to its last unit is
        /// not free with <paramref name="keepLast"/>.
        /// </summary>
        public static bool IsFree(World world, EntityId source, bool keepLast) => IsFree(world, source, keepLast ? 1 : 0);

        /// <summary><see cref="IsFree(World, EntityId)"/>, counting only the wood <see cref="Spare(World, in SceneryData, int)"/> leaves to take.</summary>
        public static bool IsFree(World world, EntityId source, int keep)
        {
            if (!IsFree(world, source))
            {
                return false;
            }

            ref SceneryData item = ref world.Entities.Scenery.Get(source);
            int spare = Spare(world, in item, keep);
            return spare > 0 && item.Reserved < spare;
        }

        /// <summary>One more carrier heads to <paramref name="source"/>; false when it is fully reserved (carriers ≥ its units, at least 1).</summary>
        public static bool Reserve(World world, EntityId source)
        {
            if (!IsFree(world, source))
            {
                return false;
            }

            world.Entities.Scenery.Get(source).Reserved++;
            return true;
        }

        /// <summary>A carrier no longer heads to <paramref name="source"/>.</summary>
        public static void Unreserve(World world, EntityId source)
        {
            if (source.Kind == EntityKind.Scenery && world.Entities.Scenery.IsAlive(source))
            {
                ref SceneryData item = ref world.Entities.Scenery.Get(source);
                item.Reserved = Math.Max(0, item.Reserved - 1);
            }
        }

        /// <summary>True when <paramref name="source"/> is a live tree or pile with wood that is not fully reserved.</summary>
        public static bool IsFree(World world, EntityId source)
        {
            EntityPool<SceneryData> scenery = world.Entities.Scenery;
            if (source.Kind != EntityKind.Scenery || !scenery.IsAlive(source) || scenery.IsDestroyRequested(source))
            {
                return false;
            }

            ref SceneryData item = ref scenery.Get(source);
            return item.Wood > 0 && item.Reserved < Math.Max(1, item.Wood);
        }

        /// <summary>True when <paramref name="source"/> is a live tree or pile with wood, of <paramref name="kinds"/>.</summary>
        public static bool IsSource(World world, EntityId source, WoodSourceKinds kinds)
        {
            EntityPool<SceneryData> scenery = world.Entities.Scenery;
            if (source.Kind != EntityKind.Scenery || !scenery.IsAlive(source) || scenery.IsDestroyRequested(source))
            {
                return false;
            }

            ref SceneryData item = ref scenery.Get(source);
            return item.Wood > 0 && Matches(world.Definitions.Scenery(item.Definition).Roles, kinds);
        }

        /// <summary>True when scenery of <paramref name="roles"/> is one of <paramref name="kinds"/>.</summary>
        public static bool Matches(SceneryRoles roles, WoodSourceKinds kinds) =>
            ((kinds & WoodSourceKinds.Trees) != 0 && (roles & SceneryRoles.Tree) != 0)
            || ((kinds & WoodSourceKinds.Piles) != 0 && (roles & SceneryRoles.Pile) != 0);

        /// <summary>
        /// Drops the carrier's wood at <paramref name="at"/> as new neutral piles, one per unit (in the original: piles are
        /// never merged); emits <c>wood.dropped</c>. A full scenery pool keeps the rest carried. Returns the units dropped.
        /// </summary>
        public static int Drop(World world, EntityId carrierId, ref UnitData carrier, WorldCoord at, long tick, ISimEventWriter events)
        {
            if (carrier.CarriedWood <= 0 || !TryPileDefinition(world.Definitions, out DefinitionIndex pile))
            {
                return 0;
            }

            int dropped = 0;
            int altitude = new Terrain.TerrainSampler(world.Map).HeightAt(at);
            while (carrier.CarriedWood > 0)
            {
                if (!world.Entities.TryCreateScenery(pile, TribeId.Neutral, at, Core.Mathematics.Angle.Zero, altitude, 0, out EntityId id))
                {
                    break;
                }

                world.Entities.Scenery.Get(id).Wood = 1;
                carrier.CarriedWood--;
                dropped++;
            }

            if (dropped > 0)
            {
                events?.Emit(WoodEvents.Dropped(tick, carrierId, dropped));
            }

            return dropped;
        }

        /// <summary>One wood pile of one unit at <paramref name="at"/> (a building shedding wood: the whirlwind, effect 14); false when none can be made.</summary>
        public static bool DropPile(World world, WorldCoord at)
        {
            if (!TryPileDefinition(world.Definitions, out DefinitionIndex pile))
            {
                return false;
            }

            int altitude = new Terrain.TerrainSampler(world.Map).HeightAt(at);
            if (!world.Entities.TryCreateScenery(pile, TribeId.Neutral, at, Core.Mathematics.Angle.Zero, altitude, 0, out EntityId id))
            {
                return false;
            }

            world.Entities.Scenery.Get(id).Wood = 1;
            return true;
        }

        /// <summary>
        /// A bite of <paramref name="points"/> growth points (wild people, D12): taken from the growth, borrowing a unit when
        /// it is empty (a 1-unit plant lasts 100 bites); at 0 units and 0 points the food is removed (depleted).
        /// </summary>
        public static void Eat(World world, EntityId food, int points, long tick, ISimEventWriter events)
        {
            EntityPool<SceneryData> scenery = world.Entities.Scenery;
            if (food.Kind != EntityKind.Scenery || !scenery.IsAlive(food) || scenery.IsDestroyRequested(food) || points <= 0)
            {
                return;
            }

            ref SceneryData item = ref scenery.Get(food);
            if (item.Growth < points)
            {
                if (item.Wood <= 0)
                {
                    Remove(world, food, SceneryRemoval.Depleted, tick, events);
                    return;
                }

                item.Wood--;
                item.Growth += world.Definitions.Source.Behaviour.Wood.PointsPerUnit;
            }

            item.Growth -= points;
            if (item.Wood <= 0 && item.Growth <= 0)
            {
                Remove(world, food, SceneryRemoval.Depleted, tick, events);
            }
        }

        /// <summary>
        /// Removes <paramref name="scenery"/> for <paramref name="reason"/> (D28): <c>scenery.removed</c>; a depleted tree
        /// with a dormant time leaves a regrowth record on its cell. Other reasons never replant.
        /// </summary>
        public static void Remove(World world, EntityId scenery, SceneryRemoval reason, long tick, ISimEventWriter events)
        {
            EntityPool<SceneryData> pool = world.Entities.Scenery;
            if (scenery.Kind != EntityKind.Scenery || !pool.IsAlive(scenery) || pool.IsDestroyRequested(scenery))
            {
                return;
            }

            ref SceneryData item = ref pool.Get(scenery);
            ref readonly SceneryStats stats = ref world.Definitions.Scenery(item.Definition);
            if (reason == SceneryRemoval.Depleted && stats.DormantTurns > 0 && (stats.Roles & SceneryRoles.Pile) == 0)
            {
                world.TreeRegrowths.Add(item.Definition, world.Map.Metrics.CellIndex(world.Map.Metrics.CellOf(item.Transform.Position)),
                    stats.DormantTurns);
            }

            events?.Emit(WoodEvents.Removed(tick, scenery, reason, item.Definition.Value));
            world.Entities.RequestDestroy(scenery);
        }

        /// <summary>The scenery definition of wood piles (the first with the pile role).</summary>
        public static bool TryPileDefinition(MatchDefinitions definitions, out DefinitionIndex pile)
        {
            for (int i = 0; i < definitions.SceneryCount; i++)
            {
                var index = DefinitionIndex.FromInt(i);
                if ((definitions.Scenery(index).Roles & SceneryRoles.Pile) != 0)
                {
                    pile = index;
                    return true;
                }
            }

            pile = default;
            return false;
        }
    }
}
