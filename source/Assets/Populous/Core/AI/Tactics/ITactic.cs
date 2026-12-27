using Populous.AI.Parameters;

namespace Populous.AI.Tactics
{
    /// <summary>
    /// One tactic of the library (design module <c>tactics</c>, part ITactic): when it can run, how well it fits, its plan,
    /// its wait conditions and the waves it asks for. Implementations are stateless: the run state lives in the runner.
    /// </summary>
    public interface ITactic
    {
        /// <summary>Its id.</summary>
        TacticId Id { get; }

        /// <summary>True if it can run now (needs met). Checked before it starts and while a wave is not launched yet.</summary>
        bool IsPossible(in TacticFacts facts);

        /// <summary>How well it fits, 0-100, before the character weight and the adaptation factor.</summary>
        int Suitability(in TacticFacts facts);

        /// <summary>Fills the plan of a new run.</summary>
        void Plan(TacticPlan plan);

        /// <summary>True if the wait condition <paramref name="condition"/> holds for <paramref name="run"/>.</summary>
        bool Test(int condition, in TacticFacts facts, in TacticRun run);

        /// <summary>True if the run has failed (its abort rule), checked before every step.</summary>
        bool Fails(in TacticFacts facts, in TacticRun run);

        /// <summary>
        /// Sets its parameter changes on the Tactic layer while it runs (the layer is rebuilt from every running tactic when one
        /// starts or ends and at every think while one runs, so a new character or skill below is followed; build on the value
        /// under the layer with <see cref="TacticSettings"/>).
        /// </summary>
        void Apply(AiParameters parameters);

        /// <summary>Shapes the wave of shape <paramref name="shape"/>; <paramref name="wave"/> starts as <see cref="WaveSpec.Default"/>.</summary>
        void Shape(int shape, ref WaveSpec wave);
    }
}
