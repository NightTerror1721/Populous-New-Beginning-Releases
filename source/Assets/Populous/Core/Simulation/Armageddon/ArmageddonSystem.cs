using System;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Behaviours.Activities;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Loop;
using Populous.Simulation.Orders;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Armageddon
{
    /// <summary>
    /// The Armageddon mode's turn (plan F11.5.4–F11.5.7). <b>Land</b>: the first turn sets the arena's trees alight and takes
    /// the sites away; the last <c>morphTurns</c> move the land to the arena. <b>Line-up</b>: the shamans stand on their
    /// places; after <c>lineUpDelay</c>, every <c>lineUpEvery</c> turns each tribe sends its batch to its ranks; once all
    /// stand, <c>readyTurns</c> later the fight; after <c>lineUpTimeout</c> the rest are put in at once and the charge comes
    /// straight away. <b>Fight</b>: <c>silenceTurns</c>, then the charge (a guard order on the centre for every fighter);
    /// fighters past the leash die; the shamans duel; every <c>endCheckTurns</c> the mode ends when one side is left. Runs once
    /// a turn, only while the mode is on.
    /// </summary>
    public sealed class ArmageddonSystem : ISimSystem
    {
        /// <summary>The system's name.</summary>
        public const string SystemName = "armageddon";

        private readonly World _world;

        /// <summary>The system of <paramref name="world"/>.</summary>
        public ArmageddonSystem(World world)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
        }

        /// <inheritdoc />
        public string Name => SystemName;

        /// <inheritdoc />
        public void Tick(SimContext context)
        {
            ArmageddonState state = _world.Armageddon;
            if (!state.IsActive || (context.Tick % _world.ActivityTicksPerTurn) != 0)
            {
                return;
            }

            ArmageddonRules rules = _world.Definitions.Source.Armageddon;
            ArmageddonPhase phase = state.Phase;
            switch (phase)
            {
                case ArmageddonPhase.Land:
                    Land(state, rules, context.Tick, context.Events);
                    break;
                case ArmageddonPhase.LineUp:
                    LineUp(state, rules, context.Tick, context.Events);
                    break;
                case ArmageddonPhase.Fight:
                    Fight(state, rules, context.Tick, context.Events);
                    break;
            }

            if (state.IsActive && state.Phase == phase)
            {
                state.Tick();
            }
        }

        private void Land(ArmageddonState state, ArmageddonRules rules, long tick, ISimEventWriter events)
        {
            int t = state.PhaseTurns;
            if (t == 0)
            {
                ArenaTerrain.BurnTrees(_world, state, rules);
                ArenaTerrain.RemoveSites(_world, state);
            }

            int count = rules.LandTurns - t;
            if (count <= rules.MorphTurns && count >= 1)
            {
                ArenaTerrain.Morph(_world, state, rules, count);
                if (count == rules.MorphTurns)
                {
                    state.Rumble = 1;
                }
                else if ((rules.MorphTurns - count) % rules.RumbleEvery == 0)
                {
                    state.Rumble = Math.Min(rules.RumbleMax, state.Rumble + 1);
                }
            }

            if (count <= 1)
            {
                state.Enter(ArmageddonPhase.LineUp);
                events?.Emit(ArmageddonEvents.PhaseEvent(tick, ArmageddonPhase.LineUp));
                PlaceShamans(state, rules, tick, events);
            }
        }

        private void LineUp(ArmageddonState state, ArmageddonRules rules, long tick, ISimEventWriter events)
        {
            int t = state.PhaseTurns;
            if (rules.LineUpTimeout > 0 && t >= rules.LineUpTimeout)
            {
                // The 1.5: past 2,880 turns the line-up stops and the fight starts with the charge at once.
                while (Batch(state, rules, tick, int.MaxValue))
                {
                }

                EnterFight(state, rules, tick, events);
                ArmageddonFight.Charge(_world, state, rules, tick, events, true);
                return;
            }

            if (state.Countdown < 0 && t >= rules.LineUpDelay && ((t - rules.LineUpDelay) % rules.LineUpEvery) == 0
                && !Batch(state, rules, tick, 0))
            {
                state.Countdown = rules.ReadyTurns;
            }

            if (state.Countdown == 0)
            {
                EnterFight(state, rules, tick, events);
            }
            else if (state.Countdown > 0)
            {
                state.Countdown--;
            }
        }

        private void Fight(ArmageddonState state, ArmageddonRules rules, long tick, ISimEventWriter events)
        {
            if (!state.Charged)
            {
                if (state.Countdown > 0)
                {
                    state.Countdown--;
                }

                if (state.Countdown <= 0)
                {
                    ArmageddonFight.Charge(_world, state, rules, tick, events, false);
                }
            }
            else
            {
                if (state.CryTurns > 0)
                {
                    state.CryTurns--;
                }

                ArmageddonFight.Leash(_world, state, rules);
            }

            if (state.DuelCountdown > 0)
            {
                state.DuelCountdown--;
            }

            if (state.DuelCountdown <= 0)
            {
                state.DuelCountdown = rules.DuelTurns + _world.Rng.NextInt(Math.Max(1, rules.DuelRandomTurns));
                if (!ArmageddonFight.Duel(_world, state, rules, tick, events))
                {
                    ArmageddonEnd.End(_world, state, tick, events, true);
                    return;
                }
            }

            if (state.PhaseTurns % rules.EndCheckTurns == 0 && ArmageddonEnd.SidesStanding(_world, state) <= 1)
            {
                ArmageddonEnd.End(_world, state, tick, events, false);
            }
        }

        private void EnterFight(ArmageddonState state, ArmageddonRules rules, long tick, ISimEventWriter events)
        {
            state.Enter(ArmageddonPhase.Fight);
            state.Countdown = rules.SilenceTurns;
            state.DuelCountdown = rules.DuelTurns + _world.Rng.NextInt(Math.Max(1, rules.DuelRandomTurns));
            events?.Emit(ArmageddonEvents.PhaseEvent(tick, ArmageddonPhase.Fight));
        }

        // Each tribe's shaman (created if missing) on her place, on the ground, still, facing the centre.
        private void PlaceShamans(ArmageddonState state, ArmageddonRules rules, long tick, ISimEventWriter events)
        {
            MapMetrics metrics = _world.Map.Metrics;
            var ground = new TerrainSampler(_world.Map);
            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                var tribe = TribeId.FromRaw(raw);
                if (state.OrderOf(tribe) < 0)
                {
                    continue;
                }

                int heading = state.HeadingOf(tribe);
                WorldCoord place = ArenaLayout.ShamanPoint(metrics, state.Centre, heading, rules);
                Angle facing = ArenaLayout.FacingCentre(heading);
                EntityId shaman = _world.ShamanLife.ShamanOf(tribe);
                if (shaman.IsNone)
                {
                    if (!ArmageddonStarter.TryFindShaman(_world.Definitions, out DefinitionIndex fallback)
                        || !_world.ShamanLife.TryRecreate(tribe, fallback, place, out shaman))
                    {
                        continue;
                    }
                }

                _world.Entities.MoveUnit(shaman, place, ground.HeightAt(place), facing, tick);
                ref UnitData unit = ref _world.Entities.Units.Get(shaman);
                if (unit.Activity.Kind != ActivityKinds.ArmageddonReady)
                {
                    ArmageddonStarter.Ready(_world, shaman, tick, events);
                }

                ArmageddonReadyActivity.Idle(_world, ref _world.Entities.Units.Get(shaman), rules);
            }
        }

        // Up to its batch (all with a huge one) of each tribe's next people to their ranks, in arena order. False when no tribe
        // had anyone left.
        private bool Batch(ArmageddonState state, ArmageddonRules rules, long tick, int all)
        {
            MapMetrics metrics = _world.Map.Metrics;
            var ground = new TerrainSampler(_world.Map);
            bool any = false;
            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                var tribe = TribeId.FromRaw(raw);
                if (state.OrderOf(tribe) < 0)
                {
                    continue;
                }

                int heading = state.HeadingOf(tribe);
                Angle facing = ArenaLayout.FacingCentre(heading);
                int batch = all > 0 ? all : state.MovePerTurnOf(tribe);
                for (int n = 0; n < batch; n++)
                {
                    int rank = state.NextRank(tribe);
                    if (!state.TryTakePending(tribe, out EntityId id))
                    {
                        break;
                    }

                    any = true;
                    if (!_world.Entities.Units.IsAlive(id) || _world.Entities.Units.IsDestroyRequested(id))
                    {
                        n--; // a gone person costs no place in the batch
                        continue;
                    }

                    ref UnitData unit = ref _world.Entities.Units.Get(id);
                    if (!ArmageddonReadyActivity.IsMustered(in unit))
                    {
                        continue;
                    }

                    WorldCoord point = ArenaLayout.RankPoint(metrics, state.Centre, heading, rank, state.PopulationOf(tribe), rules);
                    _world.Entities.MoveUnit(id, point, ground.HeightAt(point), facing, tick);
                    ArmageddonReadyActivity.Stand(_world, ref _world.Entities.Units.Get(id), rules);
                }
            }

            return any;
        }
    }
}
