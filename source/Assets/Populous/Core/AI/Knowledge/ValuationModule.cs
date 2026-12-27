using Populous.AI.Tasks;
using Populous.Core.Hashing;
using Populous.Core.Serialization;
using Populous.Simulation.Events;

namespace Populous.AI.Knowledge
{
    /// <summary>
    /// The Valuation module (plan F15.3, design module <c>valuation</c>): refreshes the tribe's <see cref="Valuation"/> (value
    /// table, worth) every <c>valuationTurns</c> AI turns; power and battle estimates are computed on demand.
    /// </summary>
    public sealed class ValuationModule : IAiModule
    {
        /// <summary>Its factory.</summary>
        public static readonly IAiModuleFactory Factory = new ValuationFactory();

        private readonly TribeAi _ai;
        private long _lastTurn = long.MinValue;

        private ValuationModule(TribeAi ai) => _ai = ai;

        /// <inheritdoc />
        public AiModuleId Id => AiModuleId.Valuation;

        /// <inheritdoc />
        public int PeriodTurns => 1;

        /// <inheritdoc />
        public void Observe(in SimEvent simEvent, in AiContext context)
        {
        }

        /// <inheritdoc />
        public void Think(in AiContext context)
        {
            int every = context.Parameters.Get(_ai.KnowledgeParameters.ValuationTurns);
            if (_lastTurn != long.MinValue && context.Turn - _lastTurn < every)
            {
                return;
            }

            _lastTurn = context.Turn;
            _ai.Shared.Census.Refresh(context.View);
            _ai.Valuation.Refresh(context.View, context.Parameters, _ai.KnowledgeParameters);
        }

        /// <inheritdoc />
        public void OnTaskEnded(in AiTask task, in AiContext context)
        {
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher) => hasher.Add(_lastTurn);

        private sealed class ValuationFactory : IAiModuleFactory
        {
            public IAiModule Create(TribeAi ai) => new ValuationModule(ai);
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        public void WriteState(StateWriter writer)
        {
            writer.Add(_lastTurn);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        public void ReadState(StateReader reader)
        {
            _lastTurn = reader.ReadLong();
        }
    }
}
