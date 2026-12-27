using System;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Simulation.Entities;
using Populous.Simulation.Loop;
using Populous.Simulation.Pieces;

namespace Populous.Simulation.Effects
{
    /// <summary>
    /// Advances every live effect once per turn, in slot order (plan F10.2, D8): follows its anchor, runs its mover and end
    /// condition, then its current phase (wait condition, then the steps due at the phase age), ages it and ends it at its
    /// lifetime or after its last phase. Effects spawned during the pass start next turn.
    /// </summary>
    public sealed class EffectSystem : ISimSystem
    {
        /// <summary>System name.</summary>
        public const string SystemName = "effects";

        private readonly World _world;

        /// <summary>The system of a world.</summary>
        public EffectSystem(World world)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
        }

        /// <inheritdoc />
        public string Name => SystemName;

        private EffectServices Services => _world.EffectServices;

        /// <inheritdoc />
        public void Tick(SimContext context)
        {
            if ((context.Tick % _world.ActivityTicksPerTurn) != 0)
            {
                return;
            }

            EntityPool<EffectData> effects = _world.Entities.Effects;
            Services.InEffectPass = true;
            try
            {
                for (int slot = 0; slot < effects.HighWater; slot++)
                {
                    if (!effects.IsAliveSlot(slot))
                    {
                        continue;
                    }

                    EntityId id = effects.IdAt(slot);
                    ref EffectData data = ref effects.AtSlot(slot);
                    if (effects.IsDestroyRequested(id) || (data.Flags & EffectFlags.Ending) != 0)
                    {
                        continue;
                    }

                    if ((data.Flags & EffectFlags.Fresh) != 0)
                    {
                        data.Flags &= ~EffectFlags.Fresh;
                        continue;
                    }

                    if ((data.Flags & EffectFlags.Paused) == 0)
                    {
                        Advance(id, context.Tick);
                    }
                }
            }
            finally
            {
                Services.InEffectPass = false;
            }
        }

        /// <summary>Advances one effect by one turn (also used by tests).</summary>
        internal void Advance(EntityId id, long tick)
        {
            EntityPool<EffectData> pool = _world.Entities.Effects;
            CompiledEffect compiled = Services.Content.Effects[pool.Get(id).Definition.Value];
            Anchor(id, compiled, tick);
            if (compiled.End.IsSet && EvaluateEnd(id, compiled))
            {
                Services.End(id);
                return;
            }

            if (!RunPhase(id, compiled))
            {
                return; // ended by a step
            }

            ref EffectData data = ref pool.Get(id);
            data.AgeTurns++;
            data.PhaseAge++;
            bool lifetimeOver = compiled.LifetimeTurns > 0 && data.AgeTurns >= compiled.LifetimeTurns;
            bool phasesOver = compiled.LifetimeTurns == 0 && !compiled.Persistent && data.Phase >= compiled.PhaseCount;
            if (lifetimeOver || phasesOver)
            {
                Services.End(id);
            }
        }

        private void Anchor(EntityId id, CompiledEffect compiled, long tick)
        {
            ref EffectData data = ref _world.Entities.Effects.Get(id);
            if (compiled.Anchor == EffectAnchor.FollowEntity && !data.TargetEntity.IsNone && (data.Flags & EffectFlags.Stays) == 0)
            {
                // It goes where the entity is, at its altitude (a flying angel's cues are drawn up there).
                WorldCoord at = Services.PositionOf(data.TargetEntity, data.Transform.Position);
                int high = Services.AltitudeOf(data.TargetEntity, data.Transform.Altitude);
                if (at != data.Transform.Position || high != data.Transform.Altitude)
                {
                    _world.Entities.MoveEffect(id, at, high, data.Transform.Heading, tick);
                }
            }

            if (!compiled.Mover.IsSet)
            {
                return;
            }

            PieceContext context = Context(id, compiled, compiled.Mover, compiled.MoverStateOffset, 0);
            WorldCoord position = data.Transform.Position;
            int altitude = data.Transform.Altitude;
            Angle heading = data.Transform.Heading;
            ((IMoverPiece)Services.Content.Registry[compiled.Mover.Piece]).Steer(ref context, ref position, ref altitude, ref heading);
            data = ref _world.Entities.Effects.Get(id);
            data.Rng = context.Rng;
            _world.Entities.MoveEffect(id, position, altitude, heading, tick);
        }

        private bool EvaluateEnd(EntityId id, CompiledEffect compiled)
        {
            ref EffectData data = ref _world.Entities.Effects.Get(id);
            return Evaluate(ref data, compiled, compiled.End, compiled.EndStateOffset, out _);
        }

        // Runs the current phase; false when a step ended the effect.
        private bool RunPhase(EntityId id, CompiledEffect compiled)
        {
            ref EffectData data = ref _world.Entities.Effects.Get(id);
            if (data.Phase >= compiled.PhaseCount)
            {
                return true;
            }

            CompiledEffects effects = Services.Content.Effects;
            CompiledPhase phase = effects.Phase(compiled.FirstPhase + data.Phase);
            if ((data.Flags & EffectFlags.PhaseStarted) == 0)
            {
                if (phase.Wait.IsSet)
                {
                    if (data.PhaseAge % phase.WaitEvery != 0 || !Evaluate(ref data, compiled, phase.Wait, phase.WaitStateOffset, out TribeId met))
                    {
                        return true;
                    }

                    if (!met.IsNeutral)
                    {
                        data.Beneficiary = met;
                    }
                }

                data.Flags |= EffectFlags.PhaseStarted;
                data.PhaseAge = 0;
            }

            int age = data.PhaseAge;
            bool done = true;
            bool cut = false;
            for (int s = 0; s < phase.StepCount; s++)
            {
                CompiledStep step = effects.Step(phase.FirstStep + s);
                data = ref _world.Entities.Effects.Get(id);
                Span<int> hitsWord = Services.Arena.Slice(data.StateOffset + step.StateOffset, 1);
                int at = step.AtParam >= 0 ? Services.Arena.Slice(data.ArgsOffset + step.AtParam, 1)[0] : step.At;
                bool finished = step.MaxHits > 0 && hitsWord[0] >= step.MaxHits;
                if (!finished && step.Piece.IsSet && IsDue(step, at, age))
                {
                    PieceContext context = Context(id, compiled, step.Piece, step.StateOffset + 1, hitsWord[0]);
                    StepOutcome outcome = ((IActionPiece)Services.Content.Registry[step.Piece.Piece]).Run(ref context);
                    data = ref _world.Entities.Effects.Get(id);
                    data.Rng = context.Rng;
                    if (outcome == StepOutcome.Hit)
                    {
                        hitsWord[0]++;
                    }
                    else if (outcome == StepOutcome.EndEffect)
                    {
                        Services.End(id);
                        return false;
                    }

                    if (!_world.Entities.Effects.IsAlive(id) || (data.Flags & EffectFlags.Ending) != 0)
                    {
                        return false;
                    }

                    finished = step.MaxHits > 0 && hitsWord[0] >= step.MaxHits;
                }

                int last = step.Every == 0 ? at : step.Until;
                if (!finished && (last < 0 || age < last))
                {
                    done = false;
                }
                else if (step.EndsPhase)
                {
                    cut = true;
                }
            }

            if (done || cut)
            {
                data = ref _world.Entities.Effects.Get(id);
                data.Phase++;
                data.Flags &= ~EffectFlags.PhaseStarted;
                data.PhaseAge = -1; // the next phase begins next turn at age 0
            }

            return true;
        }

        private static bool IsDue(in CompiledStep step, int at, int age)
        {
            if (age == at)
            {
                return true;
            }

            return step.Every > 0 && age > at && (step.Until < 0 || age <= step.Until) && (age - at) % step.Every == 0;
        }

        private bool Evaluate(ref EffectData data, CompiledEffect compiled, CompiledPiece piece, int stateOffset, out TribeId met)
        {
            Span<int> block = Services.Arena.Slice(data.StateOffset + stateOffset, CompiledEffect.ProgressWords + piece.StateWords);
            var context = new ConditionContext
            {
                Services = Services,
                Args = ArgsOf(ref data, compiled, piece),
                Progress = block.Slice(0, CompiledEffect.ProgressWords),
                State = block.Slice(CompiledEffect.ProgressWords),
                Position = data.Transform.Position,
                Altitude = data.Transform.Altitude,
                CellRadius = 0,
                Owner = data.Owner,
                Subject = data.TargetEntity,
                Checks = data.PhaseAge,
            };
            ((IConditionPiece)Services.Content.Registry[piece.Piece]).Evaluate(ref context);
            met = context.Met ? context.MetTribe : TribeId.Neutral;
            return context.Met;
        }

        private PieceContext Context(EntityId id, CompiledEffect compiled, CompiledPiece piece, int stateOffset, int hits)
        {
            ref EffectData data = ref _world.Entities.Effects.Get(id);
            return new PieceContext
            {
                Services = Services,
                Effect = id,
                Args = ArgsOf(ref data, compiled, piece),
                State = Services.Arena.Slice(data.StateOffset + stateOffset, piece.StateWords),
                Tribe = data.Owner,
                Owner = data.Owner,
                Beneficiary = data.Beneficiary,
                Position = data.Transform.Position,
                Target = data.Target,
                Origin = data.Origin,
                TargetEntity = data.TargetEntity,
                Source = data.Source,
                PhaseAge = data.PhaseAge,
                Age = data.AgeTurns,
                Hits = hits,
                Rng = data.Rng,
            };
        }

        private ReadOnlySpan<int> ArgsOf(ref EffectData data, CompiledEffect compiled, CompiledPiece piece)
        {
            if (data.ArgsOffset < 0)
            {
                return Services.Content.Tables.Pool.Slice(piece.Args, piece.ArgCount);
            }

            return Services.Arena.Slice(data.ArgsOffset + compiled.ParamCount + (piece.Args - compiled.ArgsStart), piece.ArgCount);
        }
    }
}
