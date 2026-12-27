using Populous.AI.Parameters;

namespace Populous.AI.Tactics
{
    /// <summary>
    /// Helpers for <see cref="ITactic.Apply"/>: changes on the Tactic layer from the value under it (Default to Skill, plus the
    /// tactics applied before), never from Level or Script; clamped by the catalog.
    /// </summary>
    public static class TacticSettings
    {
        /// <summary>Sets <paramref name="id"/> to <paramref name="value"/>.</summary>
        public static void Set(AiParameters parameters, string id, int value) =>
            parameters.Set(parameters.Catalog.Require(id), AiParameterLayer.Tactic, value);

        /// <summary>Adds <paramref name="delta"/> to the value under the Tactic layer.</summary>
        public static void Add(AiParameters parameters, string id, int delta)
        {
            int index = parameters.Catalog.Require(id);
            parameters.Set(index, AiParameterLayer.Tactic, Below(parameters, index) + delta);
        }

        /// <summary>Multiplies the value under the Tactic layer by <paramref name="percent"/> / 100.</summary>
        public static void Scale(AiParameters parameters, string id, int percent)
        {
            int index = parameters.Catalog.Require(id);
            parameters.Set(index, AiParameterLayer.Tactic, (int)((long)Below(parameters, index) * percent / 100));
        }

        // The value under the Tactic layer, with the changes of the tactics applied before this one.
        private static int Below(AiParameters parameters, int index)
        {
            if (parameters.IsSet(index, AiParameterLayer.Tactic))
            {
                return parameters.GetLayer(index, AiParameterLayer.Tactic);
            }

            return parameters.GetBelow(index, AiParameterLayer.Tactic);
        }
    }
}
