using System;
using Populous.AI;
using Populous.AI.Claims;
using Populous.AI.Operations;
using Populous.AI.Squads;
using Populous.Core.Identity;
using Populous.Spectator;

namespace Populous.App.Spectating
{
    /// <summary>
    /// The spectator's read-only view of the AI (plan F19.7 P3/P10): copies each tribe's strategy and squads out of
    /// <see cref="AiSystem"/>; never writes to it. A tribe's plan is worked out once per simulation tick.
    /// </summary>
    public sealed class AiIntentView : IAiIntentView
    {
        private readonly AiSystem _ai;
        private readonly AiPlan[] _plans = new AiPlan[TribeId.MaxTribes + 1];
        private readonly long[] _planTick = new long[TribeId.MaxTribes + 1];

        /// <summary>A view over <paramref name="ai"/>.</summary>
        public AiIntentView(AiSystem ai)
        {
            _ai = ai ?? throw new ArgumentNullException(nameof(ai));
            for (int i = 0; i < _planTick.Length; i++)
            {
                _planTick[i] = long.MinValue;
            }
        }

        /// <inheritdoc />
        public bool TryGetPlan(TribeId tribe, out AiPlan plan)
        {
            TribeAi ai = tribe.IsNeutral || tribe.Raw > TribeId.MaxTribes ? null : _ai.For(tribe);
            if (ai == null)
            {
                plan = default;
                return false;
            }

            long tick = ai.Context().Tick;
            int raw = tribe.Raw;
            if (_planTick[raw] != tick)
            {
                _planTick[raw] = tick;
                _plans[raw] = Read(ai);
            }

            plan = _plans[raw];
            return true;
        }

        /// <inheritdoc />
        public int CopySquads(TribeId tribe, Span<IntentSquad> into)
        {
            TribeAi ai = tribe.IsNeutral || tribe.Raw > TribeId.MaxTribes ? null : _ai.For(tribe);
            if (ai == null)
            {
                return 0;
            }

            SquadStore store = ai.Squads;
            int n = 0;
            for (int slot = 0; slot < SquadStore.Capacity && n < into.Length; slot++)
            {
                if (!store.IsUsed(slot))
                {
                    continue;
                }

                ref Squad squad = ref store.At(slot);
                if (squad.State == SquadState.Done)
                {
                    continue;
                }

                IntentPhase phase = PhaseOf(squad.State);
                bool atRally = phase == IntentPhase.Gather || phase == IntentPhase.Hold;
                into[n++] = new IntentSquad
                {
                    Id = squad.Task.Value,
                    Kind = KindOf(squad.Role),
                    Phase = phase,
                    Centre = atRally ? squad.Rally : squad.Centre,
                    Target = squad.Target,
                    Enemy = squad.Enemy,
                    Units = ai.Claims.CountOf(ClaimOwner.ForTask(squad.Task)),
                    Opener = squad.HasOpener && !squad.OpenerDone ? squad.Opener : AiPlan.NoSpell,
                };
            }

            return n;
        }

        /// <summary>The spectator's phase for a squad state.</summary>
        public static IntentPhase PhaseOf(SquadState state)
        {
            switch (state)
            {
                case SquadState.Gather:
                    return IntentPhase.Gather;
                case SquadState.Hold:
                    return IntentPhase.Hold;
                case SquadState.Embark:
                case SquadState.Ride:
                    return IntentPhase.Ride;
                case SquadState.Engage:
                    return IntentPhase.Fight;
                case SquadState.Retreat:
                    return IntentPhase.Retreat;
                default:
                    return IntentPhase.March; // Move, Regroup
            }
        }

        /// <summary>The spectator's kind for a squad role.</summary>
        public static IntentSquadKind KindOf(SquadRole role)
        {
            switch (role)
            {
                case SquadRole.Assault:
                    return IntentSquadKind.Assault;
                case SquadRole.Raid:
                    return IntentSquadKind.Raid;
                case SquadRole.Finish:
                    return IntentSquadKind.Finish;
                case SquadRole.Defence:
                    return IntentSquadKind.Defence;
                default:
                    return IntentSquadKind.Other;
            }
        }

        private static AiPlan Read(TribeAi ai)
        {
            Populous.AI.Strategy.StrategyState strategy = ai.StrategyState;
            var plan = new AiPlan { Charging = AiPlan.NoSpell, Target = strategy.Target };
            if (ai.Defeated)
            {
                plan.Stance = AiPlanStance.Defeated;
            }
            else if (!ai.Enabled)
            {
                plan.Stance = AiPlanStance.Off;
            }
            else if (strategy.Surrendered)
            {
                plan.Stance = AiPlanStance.Surrendered;
            }
            else if (strategy.Dormant)
            {
                plan.Stance = AiPlanStance.Dormant;
            }

            if (strategy.Active && strategy.HasMilitaryGoal)
            {
                plan.HasGoal = true;
                plan.Goal = strategy.MilitaryGoal;
            }
            else if (strategy.Active && strategy.HasEconomicGoal)
            {
                plan.HasGoal = true;
                plan.Goal = strategy.EconomicGoal;
            }

            SquadStore store = ai.Squads;
            for (int slot = 0; slot < SquadStore.Capacity; slot++)
            {
                if (!store.IsUsed(slot))
                {
                    continue;
                }

                ref Squad squad = ref store.At(slot);
                bool attack = squad.Role == SquadRole.Assault || squad.Role == SquadRole.Raid || squad.Role == SquadRole.Finish;
                if (!attack || squad.State == SquadState.Done || squad.State == SquadState.Gather || squad.State == SquadState.Hold)
                {
                    continue;
                }

                plan.Attacks++;
                plan.Marching += ai.Claims.CountOf(ClaimOwner.ForTask(squad.Task));
            }

            if (ai.Module(AiModuleId.Spells) is SpellsModule spells && spells.ChargeHead >= 0)
            {
                plan.Charging = spells.ChargeHead;
            }

            return plan;
        }
    }
}
