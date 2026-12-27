using System;
using Populous.Core.Identity;
using Populous.Data.Definitions;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Loop;

namespace Populous.Simulation.Buildings
{
    /// <summary>
    /// <c>buildings.sites</c>: every tick, a building under construction takes its stage from its wood (<c>building.stage</c>)
    /// and completes when all of it is in (<c>building.completed</c>; level points snapped, F9.8); its crew then steps off and
    /// its orders end once all are ready (or after <c>closeMaxTurns</c>). Every <c>surveyEveryTurns</c> own turns of a site the
    /// coordinator surveys it and hands out tasks (<see cref="BuilderTasks"/>); a plan with nothing but wood missing (nobody on
    /// its body, its builders included), at least <c>startWoodUnits</c> in and one builder ready becomes a building under
    /// construction (<c>building.started</c>; its body now blocks walking). A plan without builders for more than
    /// <c>expireIdleChecks</c> checks (every <c>expireCheckTurns</c> turns) is removed. No allocation.
    /// </summary>
    public sealed class BuildingSiteSystem : ISimSystem
    {
        /// <summary>The system's name.</summary>
        public const string SystemName = "buildings.sites";

        private readonly World _world;

        /// <summary>The site system of <paramref name="world"/>.</summary>
        public BuildingSiteSystem(World world)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
        }

        /// <inheritdoc />
        public string Name => SystemName;

        /// <inheritdoc />
        public void Tick(SimContext context)
        {
            EntityPool<BuildingData> buildings = _world.Entities.Buildings;
            SiteRules rules = _world.Definitions.Source.Economy.Sites;
            int ticksPerTurn = _world.ActivityTicksPerTurn;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (!buildings.IsAliveSlot(slot) || buildings.IsDestroyRequested(buildings.IdAt(slot)))
                {
                    continue;
                }

                ref BuildingData building = ref buildings.AtSlot(slot);
                EntityId id = buildings.IdAt(slot);
                bool turnTick = BuildingTurn.IsTurnTick(context.Tick, building.TurnSeed, ticksPerTurn);
                long own = BuildingTurn.Own(context.Tick, building.TurnSeed, ticksPerTurn);
                if (building.OnFire)
                {
                    continue; // burning (state 4): only the fire runs; no site until it is out
                }

                if (building.Phase == BuildingPhase.Active && building.CloseTurns > 0)
                {
                    // The finished building's crew steps off; released when all are ready or the cap runs out.
                    if (turnTick && (!BuildingMachine.CloseTurn(ref building) || AnyReady(slot, true)))
                    {
                        BuildingMachine.ReleaseCrew(_world, id);
                    }

                    continue;
                }

                if (building.Phase == BuildingPhase.Active)
                {
                    // A damaged building under repair (F9.11, D15): back to full stage once its wood is back.
                    if (BuildingRepair.IsSite(_world.Definitions, in building))
                    {
                        if (turnTick && BuildingTurn.Every(own, rules.SurveyEveryTurns))
                        {
                            Survey(slot, id, ref building, context);
                        }
                    }
                    else if (building.Stage != BuildingStages.Complete)
                    {
                        BuildingWood.ShowComplete(_world, id, context.Tick, context.Events);
                        BuildingMachine.Complete(_world, id, context.Tick, context.Events); // repaired: the builders leave
                    }

                    continue;
                }

                if (building.Phase != BuildingPhase.Plan && building.Phase != BuildingPhase.Construction)
                {
                    continue;
                }

                if (building.Phase == BuildingPhase.Construction && UpdateStage(slot, id, ref building, context))
                {
                    continue;
                }

                if (!turnTick)
                {
                    continue;
                }

                if (building.Phase == BuildingPhase.Plan && Expired(slot, id, ref building, own, rules, context))
                {
                    continue;
                }

                if (BuildingTurn.Every(own, rules.SurveyEveryTurns))
                {
                    Survey(slot, id, ref building, context);
                }
            }
        }

        // Stage from wood; complete at full cost. True when it completed.
        private bool UpdateStage(int slot, EntityId id, ref BuildingData building, SimContext context)
        {
            if (!BuildingWood.Restage(_world, id, BuildingStages.Complete, context.Tick, context.Events)
                || _world.Entities.Buildings.Get(id).Stage != BuildingStages.Complete)
            {
                return false;
            }

            BuildingMachine.Complete(_world, id, context.Tick, context.Events);
            return true;
        }

        private bool Expired(int slot, EntityId id, ref BuildingData building, long own, SiteRules rules, SimContext context)
        {
            if (_world.Rosters.Count(slot, RosterKind.Builders) > 0)
            {
                building.IdleChecks = 0;
                return false;
            }

            if (own % Math.Max(1, rules.ExpireCheckTurns) != 0)
            {
                return false;
            }

            if (building.IdleChecks < byte.MaxValue)
            {
                building.IdleChecks++;
            }

            if (building.IdleChecks <= rules.ExpireIdleChecks)
            {
                return false;
            }

            BuildingSpawner.Remove(_world, id, context.Tick, context.Events);
            return true;
        }

        private void Survey(int slot, EntityId id, ref BuildingData building, SimContext context)
        {
            SiteSurveyResult survey = SiteSurvey.Run(_world, slot);
            building.SiteNeeds = survey.Needs;
            BuilderTasks.Assign(_world, slot, survey);
            if (building.Phase != BuildingPhase.Plan)
            {
                return;
            }

            int startWood = _world.Definitions.Building(building.Definition).Definition.StartWoodUnits;
            if (!survey.OnlyWood || building.Wood < startWood || !AnyReady(slot, false))
            {
                return;
            }

            BuildingMachine.Start(_world, id, context.Tick, context.Events);
            BuilderTasks.Assign(_world, slot, SiteSurvey.Run(_world, slot));
        }

        // The site is started by a builder ready: stepped off and facing it (the original's 9 / sub 6).
        private bool AnyReady(int slot, bool all)
        {
            System.ReadOnlySpan<EntityId> builders = _world.Rosters.Of(slot, RosterKind.Builders);
            EntityPool<UnitData> units = _world.Entities.Units;
            for (int i = 0; i < builders.Length; i++)
            {
                bool ready = units.IsAlive(builders[i]) && Behaviours.Activities.BuildActivity.IsReady(in units.Get(builders[i]));
                if (ready != all)
                {
                    return ready;
                }
            }

            return all;
        }
    }
}
