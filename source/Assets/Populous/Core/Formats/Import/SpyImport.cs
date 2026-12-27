using System.Collections.Generic;
using Populous.Data.Definitions;
using Populous.Data.Pieces;

namespace Populous.Formats.Import
{
    /// <summary>The spies' effects.</summary>
    internal static class SpyImport
    {
        /// <summary>
        /// <c>spy-set-fire</c>: the burn order's fire: the target tree, plant or pile alone (the burnable scenery nearest to
        /// the target entity on its cell) goes to state 5, the same fire as a burnt cell's (76 turns, the fire at its foot and
        /// its light). <c>spy-sabotage</c>: the spark when a saboteur sets a building alight (in the original: effect 0x1d
        /// <c>big-fire</c> and sound 0x36).
        /// </summary>
        public static IReadOnlyList<EffectDefinition> Effects() => new[]
        {
            new EffectDefinition("spy-set-fire", 1, new[]
            {
                new EffectPhaseDefinition(new[]
                {
                    new EffectStepDefinition(PieceArgs.Of(0), 0, -1, 0, new PieceUse("burn-obstacles", PieceArgs.ObjectOf(
                        ("targets", PieceArgs.ObjectOf(
                            ("shape", PieceArgs.Of("cell")),
                            ("centre", PieceArgs.Of("target-entity")),
                            ("size", PieceArgs.Of(0)),
                            ("kinds", PieceArgs.ListOf(PieceArgs.Of("scenery"))),
                            ("relation", PieceArgs.ListOf(PieceArgs.Of("any"))),
                            ("pick", PieceArgs.Of("nearest")),
                            ("count", PieceArgs.Of(1)))),
                        ("fire", PieceArgs.Of("fire")),
                        ("turns", PieceArgs.Of(SpellEffectsImport.BurntFireTurns)),
                        ("look", PieceArgs.Of("burnt-fire-light")),
                        ("size", PieceArgs.Of(0x20))))),
                }),
            }),
            new EffectDefinition("spy-sabotage", 1, new[]
            {
                new EffectPhaseDefinition(new[]
                {
                    new EffectStepDefinition(PieceArgs.Of(0), 0, -1, 0, new PieceUse("spawn-effect", PieceArgs.ObjectOf(
                        ("effect", PieceArgs.Of("big-fire"))))),
                    new EffectStepDefinition(PieceArgs.Of(0), 0, -1, 0, new PieceUse("cue", PieceArgs.ObjectOf(
                        ("cue", PieceArgs.Of("spy-sabotage")),
                        ("at", PieceArgs.Of("target"))))),
                }),
            }),
        };
    }
}
