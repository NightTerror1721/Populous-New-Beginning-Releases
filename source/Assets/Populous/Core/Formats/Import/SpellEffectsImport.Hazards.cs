using System;
using System.Collections.Generic;
using Populous.Data.Definitions;
using Populous.Data.Pieces;
using Populous.Formats.Constants;

namespace Populous.Formats.Import
{
    // The hazards' effects (part of SpellEffectsImport).
    internal static partial class SpellEffectsImport
    {
        // Plan F10.15: the moving hazards and the swamp.
        private static IEnumerable<EffectDefinition> Hazards(Func<ConstantField, int> read)
        {
            yield return Visual("ww-element", 1);
            yield return Visual("ww-dust", 8);
            yield return Visual("splash", 16);
            // Level effects 84 REEDY_GRASS (in the original: sprite 0x219 + rand % 12) and 85 SWAMP_MIST (in the original:
            // random start frame): state 11, they stay (a linked one while its trigger lives [deviation: forever], an unlinked
            // one forever).
            yield return Persistent("reedy-grass", Step(0, Use("cue", ("cue", T("reedy-grass")), ("at", T("target")), ("roll", I(12)))));
            yield return Persistent("swamp-mist", Step(0, Cue("swamp-mist")));

            // Whirlwind: 200 active turns, then 24 collapsing (its column drops an element a turn, the dust goes on); 120 u a
            // turn, back to the cast point for 100 turns, then away from the caster. Each active turn on its cell: people of
            // any tribe but the shielded (also put out of the buildings) caught on its spiral for 11 … 18 turns, then thrown
            // 192 at a random heading and 230 up, 700 damage through the shield when they land hard on land; buildings (not the
            // vault or prison) with a chance of 2 in 8 shed a wood pile and lose 100 wood; trees with a chance of 4 in 8 lose
            // 100 wood, a branch flying off on the spiral; plants gone; wood piles taken up and thrown; a simple blast on each
            // vehicle; the plague's flies caught. Every turn the dust and the loop sound (0xa3, stopped once 12 turns are
            // left).
            const int active = 200;
            const int collapse = 24; // turns its column takes to drop
            const int loopTail = 12; // the loop sound stops with this many turns left
            var ww = new List<EffectStepDefinition>
            {
                Step(0, Cue("ww-element")), // one cue: the view draws the 16 elements as a column and its collapse
                Step(0, Use("cue", ("cue", T("ww-loop")), ("at", T("self"))), every: 1, until: active + collapse - loopTail - 1),
                Step(0, Use("cue", ("cue", T("ww-dust")), ("at", T("self"))), every: 1),
            };
            PieceArgs Cell(string kinds) => Sel("cell", 0, "any", kinds: kinds, centre: "self");
            ww.Add(Step(0, Lifting("lift", ("targets", Sel("cell", 0, "any", notRoles: new[] { "angel-of-death" }, notStatus: "shield", forbid: "airborne", centre: "self")),
                ("buildings", Cell("buildings")), ("active", I(active)),
                ("fallDamage", I(read(DefinitionsImporter.Field("FALL_OUT_OF_WW_DAMAGE", ConstantUnit.Damage, 700)))), ("fallSpeed", I(200)),
                ("landMinSpeed", I(100)), ("silentWild", B(true)), ("startRoll", I(8)),
                ("grabCue", T("ww-grab")), ("shamanGrabCue", T("ww-grab-shaman")), ("flightCue", T("ww-flight")), ("shamanFlightCue", T("ww-flight-shaman")),
                ("flightMinUp", I(91)), ("landCue", T("ww-land")), ("shamanLandCue", T("ww-land-shaman")), ("landEffect", T("smoke"))), every: 1, until: active - 1));
            // A building left standing gets its repair delay (SW_BLDG_DAMAGE_DELAY).
            ww.Add(Step(0, Lifting("shed-wood", ("targets", Cell("buildings")), ("chance", I(2)), ("outOf", I(8)),
                ("before", PieceArgs.ListOf(UseArgs("eject-occupants", ("on", T("target-entity"))))), ("pile", B(true)), ("units", I(1)),
                ("stageCap", I(3)), ("skipNeverSink", B(true)), ("cue", T("ww-building-hit")), ("faces", B(true)), ("repairDelay", B(true))), every: 1,
                until: active - 1));
            ww.Add(Step(0, Lifting("tree-damage", ("targets", Cell("scenery")), ("amount", I(100)), ("branch", T("tumbling-branch")), ("chance", I(4)),
                ("outOf", I(8))), every: 1, until: active - 1));
            ww.Add(Step(0, Use("remove-scenery", ("targets", Cell("scenery")), ("what", T("plants"))), every: 1, until: active - 1));
            ww.Add(Step(0, Lifting("lift-piles", ("targets", Cell("scenery"))), every: 1, until: active - 1));
            ww.Add(Step(0, Use("spawn-at-each", ("targets", Cell("vehicles")), ("effect", T("simple-blast"))), every: 1, until: active - 1));
            ww.Add(Step(0, Lifting("lift-flies", ("spread", I(4))), every: 1, until: active - 1));
            ww.Add(Step(0, Use("disturb-flyers", ("targets", Sel("cell", 0, "any", roles: new[] { "angel-of-death" }, centre: "self", seeHidden: true))),
                every: 1, until: active - 1));
            yield return new EffectDefinition("whirlwind", active + collapse, new[] { new EffectPhaseDefinition(ww) }, anchor: "mover",
                mover: Use("drift", ("speed", I(120)), ("biasBackTurns", I(100)), ("backSpread", I(0xe3)), ("awaySpread", I(0x1aa)),
                    ("backReroll", I(8)), ("awayReroll", I(32))));

            // Insect plague: 200 turns, 80 u a turn, 200 up, within 3,072 of the cast point; its buzz (0xa4) every turn it has
            // no sound playing. Every 64 turns it looks (when its life left & 63 is 0) for the first building in a spiral of
            // 167 cells round the cast point whose owner is not the caster and that it has not visited (the last 10 remembered;
            // the 1.5 skips the vault and the prison), and drives up to 6 out with 100 damage; every 8 turns the people of its
            // own cell and ring-1 cells 0 … 6 (8 cells: (x − 1, z) is not one) not the caster's, wild and neutral too, but
            // never shamans or angels, run away (state 26, scream 0x51) with 100 damage; ghosts there vanish. Ours: allies and
            // their buildings are spared, as the 1.5 with SWARM_IGNORES_ALLIES.
            int swarm = read(DefinitionsImporter.Field("SWARM_PERSON_DAMAGE", ConstantUnit.Damage, 100));
            string[] immune = { "shaman", "angel-of-death" };
            yield return new EffectDefinition("insect-plague", 200, new[]
            {
                new EffectPhaseDefinition(new[]
                {
                    Step(0, Use("cue", ("cue", T("insect-swarm")), ("at", T("self")))),
                    Step(0, Use("cue", ("cue", T("insect-buzz")), ("at", T("self"))), every: 1),
                    Step(0, Use("spawn-swarm", ("flies", I(60)), ("spread", I(0x100)), ("hover", I(0x40)), ("flyVelocity", I(0x80)),
                        ("ownerColourOneIn", I(4)), ("startHeight", I(0x32)))),
                    Step(0, Use("seek-building", ("targets", Sel("spiral", 167, "enemy,neutral", kinds: "buildings", centre: "target")), ("every", I(64)),
                        ("life", I(200)), ("remember", I(10)), ("skipLevelOnly", B(true))), every: 1),
                    Step(0, Use("visit-building", ("speed", I(80)), ("height", I(200)), ("arrive", I(0x70)), ("holdTurns", I(4)), ("spread", I(0x100)),
                        ("flyVelocity", I(0x80)), ("arrived", PieceArgs.ListOf(UseArgs("eject-occupants", ("on", T("target-entity")), ("max", I(6)),
                        ("flee", B(true)), ("damage", I(swarm)), ("fleeCue", T("flee-scream")), ("unmask", B(true)))))), every: 1),
                    Step(0, Use("move-swarm", ("life", I(200)), ("fadeTurns", I(15)), ("hoverPull", I(0x80)), ("seekPull", I(0x40)), ("reach", I(200)),
                        ("sink", I(0x23))), every: 1),
                    Step(0, Use("scatter", ("targets", Sel("spiral", 7, "enemy,neutral,wild", notRoles: immune, forbid: "in-building,listening",
                        notStatus: "ghost", centre: "self")), ("damage", I(swarm)), ("fleeCue", T("flee-scream")),
                        ("fleeing", Sel("spiral", 7, "any", forbid: "carried", centre: "self")), ("ejectRiders", B(true)), ("unmask", B(true))), every: 8),
                    Step(0, Use("kill", ("targets", Sel("spiral", 7, "enemy,neutral,wild", notRoles: immune, require: "ghost",
                        forbid: "in-building,listening", centre: "self"))), every: 8),
                }),
            }, anchor: "mover", mover: Use("wander", ("speed", I(80)), ("leash", I(3072)), ("height", I(200)), ("turn", I(128)), ("count", I(32))));

            // Swamp: 32,000 turns (the literal of the original, the 1.5's SWAMP_DURATION default; constant.dat has none), at
            // most 30 a tribe (the oldest go); its gurgle (0xaa) every turn it has no sound playing; its look (one cue: the
            // view draws the 9 mists and the reeds of its valid cells, variant 0 … 9 in the param). Every 4th turn where (age +
            // phase) % 4 is 0 (drawn at spawn; the "phase" parameter keeps the turns until then, a countdown) the people of its
            // 3 × 3 cells drown in selection order, any owner, shamans, wild, shielded and invisible included, but not angels,
            // airborne, dying or inside; a ghost among them vanishes uncounted; it ends after 10 drownings or when more of its
            // cells are open sea or lava / scorched than land. Its owner may remove it within one cell (in the original:
            // sparkle and sound 0x6a); a site's levelling ends it.
            const int checkEvery = 4;
            int kills = read(DefinitionsImporter.Field("SWAMP_NUM_PEOPLE", ConstantUnit.Count, 10));
            PieceArgs Drownable() => Sel("square", 1, "any", notRoles: new[] { "angel-of-death" }, forbid: "airborne,inside", centre: "self",
                seeHidden: true);
            yield return new EffectDefinition("swamp", read(DefinitionsImporter.Field("SWAMP_DURATION", ConstantUnit.Turns, 32000)), new[]
            {
                new EffectPhaseDefinition(new[]
                {
                    Step(0, Use("limit-effects", ("max", I(30)))),
                    Step(0, Use("cue", ("cue", T("swamp-gurgle")), ("at", T("self"))), every: 1),
                    Step(0, Use("cue", ("cue", T("swamp")), ("at", T("self")), ("roll", I(10)))),
                    Step("$phase", Use("kill", ("targets", Drownable()), ("death", T("swamp-drowned")), ("cue", T("swamp-drown-death")),
                        ("shamanCue", T("swamp-drown-death-shaman")), ("endAfter", I(kills)), ("ghostsUncounted", B(true))), every: checkEvery),
                    Step("$phase", Use("end-on-failed-ground", ("size", I(1)), ("scorchedAtLeast", I(0x80))), every: checkEvery),
                }),
            }, new[] { new EffectParamDefinition("phase", "int", roll: checkEvery, countdown: true) },
                tags: new[] { EffectTags.EndsOnSiteLevelling }, ownerRemoval: new EffectRemovalDefinition(1, "swamp-removed"));
        }
    }
}
