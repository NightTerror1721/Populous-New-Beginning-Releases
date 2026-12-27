using Populous.AI.Tasks;
using Populous.Core.Hashing;
using Populous.Core.Serialization;
using Populous.Simulation.Events;
using Populous.Simulation.Spells;
using Populous.Simulation.Triggers;

namespace Populous.AI.Knowledge
{
    /// <summary>
    /// The Capabilities module (plan F15.3, design module <c>capabilities</c>): recounts the tribe's
    /// <see cref="CapabilitySet"/> every <c>capabilityTurns</c> AI turns, and at its next turn after anything that can change
    /// it (a reward given, a building finished or lost, a spell charged or cast).
    /// </summary>
    public sealed class CapabilitiesModule : IAiModule
    {
        /// <summary>Its factory.</summary>
        public static readonly IAiModuleFactory Factory = new CapabilitiesFactory();

        private readonly TribeAi _ai;
        private long _lastTurn = long.MinValue;
        private bool _dirty = true;

        private CapabilitiesModule(TribeAi ai) => _ai = ai;

        /// <inheritdoc />
        public AiModuleId Id => AiModuleId.Capabilities;

        /// <inheritdoc />
        public int PeriodTurns => 1;

        /// <inheritdoc />
        public void Observe(in SimEvent simEvent, in AiContext context)
        {
            SimEventKind kind = simEvent.Kind;
            if (kind == TriggerEvents.RewardGiven || kind == SimEventKinds.BuildingCompleted || kind == SimEventKinds.BuildingDestroyed
                || kind == SimEventKinds.BuildingRemoved || kind == SpellCharging.Charged || kind == Casting.Cast)
            {
                _dirty = true;
            }
        }

        /// <inheritdoc />
        public void Think(in AiContext context)
        {
            int every = context.Parameters.Get(_ai.KnowledgeParameters.CapabilityTurns);
            if (!_dirty && _lastTurn != long.MinValue && context.Turn - _lastTurn < every)
            {
                return;
            }

            // After a change, count again even when another tribe counted a few ticks ago (that pass may predate it).
            _ai.Shared.Census.Refresh(context.View, force: _dirty);
            _dirty = false;
            _lastTurn = context.Turn;
            _ai.Capabilities.Recompute(context.View);
        }

        /// <inheritdoc />
        public void OnTaskEnded(in AiTask task, in AiContext context)
        {
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(_lastTurn);
            hasher.Add(_dirty);
        }

        private sealed class CapabilitiesFactory : IAiModuleFactory
        {
            public IAiModule Create(TribeAi ai) => new CapabilitiesModule(ai);
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        public void WriteState(StateWriter writer)
        {
            writer.Add(_lastTurn);
            writer.Add(_dirty);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        public void ReadState(StateReader reader)
        {
            _lastTurn = reader.ReadLong();
            _dirty = reader.ReadBool();
        }
    }
}
