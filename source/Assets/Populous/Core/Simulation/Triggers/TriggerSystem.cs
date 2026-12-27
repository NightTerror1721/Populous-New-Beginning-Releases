using System;
using Populous.Core.Identity;
using Populous.Data.Levels;
using Populous.Simulation.Effects;
using Populous.Simulation.Events;
using Populous.Simulation.Loop;
using Populous.Simulation.Pieces;

namespace Populous.Simulation.Triggers
{
    /// <summary>
    /// Runs the level's triggers once per turn (plan F10.6): rest and delay countdowns, conditions (combined by the trigger's
    /// mode; progress per tribe), the chance gate, then the actions in order for the tribe that met them; after firing every
    /// tribe's progress goes back to 0, the uses count down (at 0 the trigger is spent), the growth gate is applied once and the
    /// trigger rests for its cooldown (a dormant-after-fire trigger goes inactive instead, until a link wakes it). The worship
    /// site a trigger watches is its binding's (<see cref="Worship.SiteBindings"/>).
    /// </summary>
    public sealed class TriggerSystem : ISimSystem
    {
        /// <summary>System name.</summary>
        public const string SystemName = "triggers";

        private readonly World _world;

        /// <summary>The system of a world.</summary>
        public TriggerSystem(World world)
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

            long turn = context.Tick / _world.ActivityTicksPerTurn;
            TriggerTable table = _world.Triggers;
            for (int i = 0; i < table.Count; i++)
            {
                ref TriggerState state = ref table.State(i);
                if (state.Spent || !state.Active)
                {
                    continue;
                }

                if (state.Cooldown > 0)
                {
                    state.Cooldown--;
                    continue;
                }

                if (state.Delay > 0)
                {
                    state.Delay--;
                    continue;
                }

                if (state.Delay == 0)
                {
                    Fire(i, state.Tribe, context);
                    continue;
                }

                if (state.Delay == TriggerTable.HeldBySite)
                {
                    continue; // met at a vault: its worshipper fires it (TriggerTable.Release)
                }

                TribeId tribe;
                bool met;
                if (state.Forced)
                {
                    met = true;
                    tribe = table[i].Source.Owner;
                    state.Forced = false;
                }
                else
                {
                    met = Evaluate(i, turn, out tribe);
                }

                state = ref table.State(i);
                state.Turns++;
                if (!met)
                {
                    continue;
                }

                TriggerGates gates = table[i].Source.Gates;
                if (gates.ChanceOneIn > 1 && Draw(i, turn, gates.ChanceOneIn) != 0)
                {
                    continue;
                }

                state.Tribe = tribe;
                if (Worship.WorshipSites.IsVault(_world, _world.SiteBindings.SiteOf(i)))
                {
                    // The library: met, it waits for the shaman's sequence (door, in, +24) to fire it.
                    state.Delay = TriggerTable.HeldBySite;
                    continue;
                }

                if (gates.DelayTurns > 0)
                {
                    state.Delay = gates.DelayTurns;
                    continue;
                }

                Fire(i, tribe, context);
            }
        }

        // The conditions of trigger i: met, and by which tribe (the first condition met names it; else the owner).
        private bool Evaluate(int index, long turn, out TribeId tribe)
        {
            CompiledTrigger trigger = _world.Triggers[index];
            ref TriggerState state = ref _world.Triggers.State(index);
            bool any = trigger.Source.Mode == ConditionMode.Any;
            bool result = !any;
            TribeId chosen = TribeId.Neutral;
            for (int c = 0; c < trigger.Conditions.Length; c++)
            {
                CompiledPiece piece = trigger.Conditions[c];
                if (!piece.IsSet)
                {
                    continue;
                }

                Span<int> block = _world.Triggers.ConditionBlock(index, c);
                var context = new ConditionContext
                {
                    Services = _world.EffectServices,
                    Args = _world.Definitions.Content.Tables.Pool.Slice(piece.Args, piece.ArgCount),
                    Progress = block.Slice(0, CompiledEffect.ProgressWords),
                    State = block.Slice(CompiledEffect.ProgressWords),
                    Position = trigger.Position,
                    CellRadius = trigger.Source.CellRadius,
                    Owner = trigger.Source.Owner,
                    Subject = _world.SiteBindings.SiteOf(index),
                    Checks = state.Turns,
                    Turn = turn,
                    Extra = state.Grown ? trigger.Source.Gates.Growth : 0,
                    TriggerPlusOne = index + 1,
                };
                ((IConditionPiece)_world.Definitions.Content.Registry[piece.Piece]).Evaluate(ref context);
                if (context.Met && chosen.IsNeutral)
                {
                    chosen = context.MetTribe;
                }

                result = any ? result || context.Met : result && context.Met;
            }

            tribe = chosen.IsNeutral ? trigger.Source.Owner : chosen;
            state = ref _world.Triggers.State(index);
            state.Tribe = tribe;
            return result && trigger.Conditions.Length > 0;
        }

        private void Fire(int index, TribeId tribe, SimContext context)
        {
            TriggerTable table = _world.Triggers;
            CompiledTrigger trigger = table[index];
            ref TriggerState state = ref table.State(index);
            state.Delay = -1;
            state.Tribe = tribe;
            context.Events.Emit(new SimEvent(context.Tick, TriggerEvents.Fired, index, tribe.Raw, 0, 0));
            if (trigger.Actions >= 0)
            {
                var piece = new PieceContext
                {
                    Services = _world.EffectServices,
                    Effect = EntityId.None,
                    Tribe = tribe,
                    Owner = trigger.Source.Owner,
                    Beneficiary = tribe,
                    Position = trigger.Position,
                    Target = trigger.Position,
                    Origin = trigger.Position,
                    TargetEntity = _world.SiteBindings.SiteOf(index),
                    Source = _world.SiteBindings.SiteOf(index),
                    Rng = EffectRandom.Seed(_world.EffectServices.Seed, ((ulong)index << 32) ^ (ulong)context.Tick),
                    TriggerPlusOne = index + 1,
                };
                _world.EffectServices.RunActions(trigger.Actions, ref piece);
            }

            state = ref table.State(index);
            for (int c = 0; c < trigger.Conditions.Length; c++)
            {
                table.ConditionBlock(index, c).Slice(0, CompiledEffect.ProgressWords).Clear();
            }

            state.Grown = true;
            state.Cooldown = trigger.Source.Gates.CooldownTurns;
            if (trigger.Source.Gates.DormantAfterFire)
            {
                // The original's uses 255: inactive until a link or script wakes it; its site stays.
                state.Active = false;
            }
            else if (state.UsesLeft > 0 && --state.UsesLeft == 0)
            {
                state.Spent = true;
                state.Active = false;
                context.Events.Emit(new SimEvent(context.Tick, TriggerEvents.Spent, index, 0, 0, 0));
            }
        }

        // A deterministic draw in 0 … n − 1 for the chance gate.
        private int Draw(int index, long turn, int n)
        {
            uint x = EffectRandom.Seed(_world.EffectServices.Seed, ((ulong)(uint)index << 40) ^ (ulong)turn);
            return (int)((ulong)x * (uint)n >> 32);
        }
    }
}
