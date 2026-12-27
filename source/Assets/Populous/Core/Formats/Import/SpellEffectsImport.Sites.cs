using System.Collections.Generic;
using Populous.Data.Definitions;
using Populous.Data.Pieces;

namespace Populous.Formats.Import
{
    // The reincarnation site's waves (part of SpellEffectsImport).
    internal static partial class SpellEffectsImport
    {
        // PREPARE_RS_LAND, effect 8: the sparkle ring and sound 0x9e at the start, then every turn `site-level` levels the
        // reached cells, ends their swamps and runs the option's actions on each: option 1 (the move) converts the wild people
        // with the conversion flash (effect 58, no population cap); option 2 (before a rebirth) sends the enemy braves,
        // warriors, preachers, spies and firewarriors not already running away (state 26) off with half their maximum health
        // off (in the original: the shield stops the damage, not the flight); both burn the trees (effect 5).
        private static IEnumerable<EffectDefinition> SiteWaves()
        {
            PieceArgs burn = UseArgs("burn-obstacles", ("targets", Sel("cell", 0, "any", kinds: "scenery")), ("fire", T("fire")),
                ("turns", I(BurntFireTurns)), ("look", T("burnt-fire-light")), ("size", I(0x20)));
            PieceArgs convert = UseArgs("convert", ("targets", Sel("cell", 0, "wild")), ("tribe", T("owner")), ("cue", T("conversion-flash")),
                ("becomes", T("brave")), ("goHome", B(true))); // a new brave, marked to walk home
            PieceArgs scare = UseArgs("scatter", ("targets", Sel("cell", 0, "enemy,ally", roles: new[] { "brave", "warrior", "preacher", "spy", "firewarrior" },
                forbid: "fleeing")), ("damagePercent", I(50)));
            yield return SiteWave("site-wave-convert", PieceArgs.ListOf(convert, burn));
            yield return SiteWave("site-wave-scare", PieceArgs.ListOf(scare, burn));

            // The slot comes with the shot.
            yield return new EffectDefinition(ReincarnationRules.OriginalPillarLanding, 1, new[]
            {
                new EffectPhaseDefinition(new[]
                {
                    Step(0, Use("place-site-pillar", ("slot", T("$slot")), ("cue", T("sphere-explode-1")))),
                }),
            }, new[] { new EffectParamDefinition("slot", "int", PieceArgs.Of(0)) });
        }

        private static EffectDefinition SiteWave(string id, PieceArgs cellActions) =>
            new EffectDefinition(id, 0, new[]
            {
                new EffectPhaseDefinition(new[]
                {
                    Step(0, Cue("site-wave")),
                    Step(0, Use("site-level", ("cellActions", cellActions)), every: 1),
                }),
            });
    }
}
