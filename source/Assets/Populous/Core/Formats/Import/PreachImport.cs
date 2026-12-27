using System.Collections.Generic;
using Populous.Data.Definitions;
using Populous.Data.Pieces;

namespace Populous.Formats.Import
{
    /// <summary>The preachers' effect.</summary>
    internal static class PreachImport
    {
        /// <summary>
        /// The conversion (in the original: effect 0x3a, the conversion flash, at the listener with sound 5): its cue at the
        /// target for the flash's 8 turns.
        /// </summary>
        public static IReadOnlyList<EffectDefinition> Effects() => new[]
        {
            new EffectDefinition("preach-conversion", 8, new[]
            {
                new EffectPhaseDefinition(new[]
                {
                    new EffectStepDefinition(PieceArgs.Of(0), 0, -1, 0, new PieceUse("cue", PieceArgs.ObjectOf(new[]
                    {
                        new KeyValuePair<string, PieceArgs>("cue", PieceArgs.Of("preach-conversion")),
                        new KeyValuePair<string, PieceArgs>("at", PieceArgs.Of("target")),
                    }))),
                }),
            }),
        };
    }
}
