using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Loop;
using Populous.Simulation.Orders;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Buildings
{
    /// <summary>
    /// <c>housing</c> (huts): on the hut's turn, auto-occupy every <c>occupyEveryTurns</c>, growth every <c>sprogEveryTurns</c>
    /// and the upgrade every <c>upgradeEveryTurns</c> (economy.huts).
    /// </summary>
    public sealed class HousingWork : IBuildingWork
    {
        // Per building definition: the unit its growth makes (sprogUnit), or -1 when that unit is not in the match.
        private readonly int[] _sprogUnit;

        /// <summary>Housing for <paramref name="definitions"/> (each hut's growth makes its <c>sprogUnit</c>, a brave by default).</summary>
        public HousingWork(MatchDefinitions definitions)
        {
            if (definitions == null)
            {
                throw new ArgumentNullException(nameof(definitions));
            }

            _sprogUnit = new int[definitions.BuildingCount];
            for (int i = 0; i < _sprogUnit.Length; i++)
            {
                string unit = definitions.Building(DefinitionIndex.FromInt(i)).Definition.SprogUnit;
                _sprogUnit[i] = definitions.TryFindUnit(unit, out DefinitionIndex index) ? index.Value : -1;
            }
        }

        /// <inheritdoc />
        public string Name => "housing";

        /// <inheritdoc />
        public bool KeepsOccupantsOut => false;

        /// <inheritdoc />
        public bool Turn(World world, EntityId id, ref BuildingData building, long own, SimContext context)
        {
            HutRules rules = world.Definitions.Source.Economy.Huts;
            BuildingStats stats = world.Definitions.Building(building.Definition);
            HutOccupancy.Prune(world, id.Index, id);
            if (stats.Has(BuildingRoles.AutoOccupy) && BuildingTurn.Every(own, rules.OccupyEveryTurns) && HutOccupancy.FreeRoom(world, id) > 0)
            {
                BuildingAutoOccupy.Try(world, id, in building, false, context);
            }

            if (stats.Has(BuildingRoles.Sprog) && BuildingTurn.Every(own, rules.SprogEveryTurns))
            {
                Grow(world, id, ref building, stats, rules, context);
            }

            return BuildingTurn.Every(own, rules.UpgradeEveryTurns) && Upgrading(world, id, ref building, stats, rules, own, context);
        }

        private void Grow(World world, EntityId id, ref BuildingData building, BuildingStats stats, HutRules rules, SimContext context)
        {
            int sprogTurns = stats.Definition.SprogTurns;
            int sprogUnit = building.Definition.Value < _sprogUnit.Length ? _sprogUnit[building.Definition.Value] : -1;
            if (sprogTurns <= 0 || sprogUnit < 0)
            {
                return;
            }

            if (!world.Tribes.CanGrow(building.Owner))
            {
                building.SprogCounter = 0;
                return;
            }

            int occupants = world.Rosters.Count(id.Index, RosterKind.Occupants);
            building.SprogCounter += HutGrowth.Step(rules.SprogPerOccupant, occupants);
            int people = world.Tribes[building.Owner].GrowthPeople;
            if (building.SprogCounter < HutGrowth.Threshold(sprogTurns, people, world.Definitions.Source.Economy.GrowthBands))
            {
                return;
            }

            building.SprogCounter = 0;

            // Born inside, where people vanish going in, then out like one leaving (straight to the door, on to the cell in
            // front of it).
            WorldCoord spawn = Behaviours.Activities.EnterBuildingActivity.WalkInPoint(world, id);
            int altitude = new TerrainSampler(world.Map).HeightAt(spawn);
            DefinitionIndex unit = DefinitionIndex.FromInt(sprogUnit);
            if (!world.Entities.TryCreateUnit(unit, building.Owner, spawn, building.Transform.Heading, altitude, context.Tick, out EntityId born))
            {
                return;
            }

            world.Tribes.NoteBorn(building.Owner, world.Definitions.Unit(unit).PopulationWeight);
            context.Events.Emit(HutEvents.Born(context.Tick, born, id));
            if (world.Definitions.Content != null)
            {
                // Effect 60 at the door, its look set to anim 0x5a1 (draw row 0x29, 8 frames, life 16), sound 0x28 for the
                // hut's player: the recipe's.
                BuildingPoints.DoorPoints(world.Entities, id, out WorldCoord door, out _);
                context.Events.Emit(EffectEvents.CueEvent(context.Tick, id, world.Definitions.Content.BuildingCues.Birth, 0, 0, door));
            }

            HutOccupancy.WalkOut(world, born, id, context.Tick);
        }

        // Progress from occupants; from the fetch percent an occupant goes for the next level's wood; full and stocked → the
        // next level. True when the hut was rebuilt.
        private static bool Upgrading(World world, EntityId id, ref BuildingData building, BuildingStats stats, HutRules rules, long own,
            SimContext context)
        {
            int full = stats.Definition.UpgradeTurns;
            int occupants = world.Rosters.Count(id.Index, RosterKind.Occupants);
            if (full <= 0 || occupants == 0 || !HutUpgrade.TryNext(world, in building, out _))
            {
                return false;
            }

            building.UpgradeProgress = Math.Min(full, building.UpgradeProgress + (rules.UpgradePerOccupant * occupants));
            int needed = HutUpgrade.WoodNeeded(world, in building);
            if (building.UpgradeProgress >= full && needed == 0)
            {
                return HutUpgrade.Upgrade(world, id, context.Tick, context.Events);
            }

            if (needed > 0 && building.OccupantsIncoming == 0 && (long)building.UpgradeProgress * 100 >= (long)full * rules.UpgradeFetchFromPercent
                && BuildingTurn.Every(own, rules.UpgradeFetchEveryTurns))
            {
                SendForWood(world, id, in building, context);
            }

            return false;
        }

        // An occupant that works for the hut comes out with two chained orders: gather wood near the door, then come back in (its load is dropped at
        // the door, where the upgrade counts it). The original adds a third, BUILD; here the rebuilt hut puts its occupants to build (D14).
        private static void SendForWood(World world, EntityId id, in BuildingData building, SimContext context)
        {
            // The first occupant that works for the hut (HutUpgrade.WorksForHut: the original takes occupants[0], only braves
            // live there).
            ReadOnlySpan<EntityId> occupants = world.Rosters.Of(id.Index, RosterKind.Occupants);
            EntityId unit = EntityId.None;
            for (int i = 0; i < occupants.Length; i++)
            {
                if (world.Entities.Units.IsAlive(occupants[i]) && HutUpgrade.WorksForHut(world, in world.Entities.Units.Get(occupants[i])))
                {
                    unit = occupants[i];
                    break;
                }
            }

            if (unit.IsNone)
            {
                return;
            }

            HutOccupancy.Leave(world, unit, context.Tick, context.Events);
            if (!world.Entities.Units.IsAlive(unit))
            {
                return;
            }

            BuildingPoints.DoorPoints(world.Entities, id, out WorldCoord door, out _);
            OrderHandle gather = world.Orders.Create(OrderRecord.Create(OrderKind.GatherWood, OrderFlags.None, building.Owner, door, EntityId.None,
                context.Tick));
            OrderHandle enter = world.Orders.Create(OrderRecord.Create(OrderKind.EnterBuilding, OrderFlags.Queue, building.Owner, door, id,
                context.Tick));
            ref UnitData data = ref world.Entities.Units.Get(unit);
            OrderIssue.IssueOne(world, unit, ref data, gather, OrderKind.GatherWood, false, context.Tick, context.Events, out _);
            OrderIssue.IssueOne(world, unit, ref data, enter, OrderKind.EnterBuilding, true, context.Tick, context.Events, out _);
            world.Orders.ReleaseIfUnreferenced(gather);
            world.Orders.ReleaseIfUnreferenced(enter);
        }
    }
}
