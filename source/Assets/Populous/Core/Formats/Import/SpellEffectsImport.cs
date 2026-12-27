using System;
using System.Collections.Generic;
using Populous.Data.Definitions;
using Populous.Data.Pieces;
using Populous.Formats.Constants;

namespace Populous.Formats.Import
{
    /// <summary>
    /// The original's effect models as effect definitions made of pieces (plan F10.12–F10.14): the visual-only effects (a cue
    /// for the strip's frames), Blast, Lightning and fire, the status spells, Ghost army, Convert, Teleport and Firestorm.
    /// Numbers from <c>constant.dat</c> where it has them; values marked [P] in the plan notes are inferred and checked against
    /// the 1.5.
    /// </summary>
    internal static partial class SpellEffectsImport
    {
        public static IEnumerable<EffectDefinition> Effects(Func<ConstantField, int> read)
        {
            int Count(string name, int exeDefault) => read(DefinitionsImporter.Field(name, ConstantUnit.Count, exeDefault));
            int personDamage = read(DefinitionsImporter.Field("BLAST_DAMAGE_PERSON", ConstantUnit.Damage, 50));
            int buildingDamage = read(DefinitionsImporter.Field("BLAST_DAMAGE_BLDG", ConstantUnit.Damage, 40));
            int friends = Count("BLAST_FRIEND_AFFECT", 5);
            int kills = Count("LIGHTNING_NUM_KILLS", 6);
            int invisible = Count("INVIS_NUM_PEOPLE", 6);
            int shielded = Count("SHIELD_NUM_PEOPLE", 6);
            int bloodlust = Count("BLOODLUST_NUM_PEOPLE", 6);
            int hypnotised = Count("HYPNO_NUM_PEOPLE", 6);

            // Visual-only effects: the strip once (lifetime = its frames), or a loop (repeat > 0).
            yield return Visual("smoke", 4);
            yield return Visual("lightning-elem", 4);
            yield return Visual("sphere-explode-1", 14);
            yield return Visual("sphere-explode-firestorm", 14); // the firestorm shot's params: speed 0x50, life 1 … 8, no lift
            yield return Visual("explosion-1", 9);
            yield return Visual("explosion-2", 12);
            yield return Visual("explosion-3", 14);
            yield return Visual("big-fire", 64, 9);
            yield return Visual("firecloud", 32); // a ring of 16 fireballs 700 up leaving smoke, drawn by the cue
            yield return Visual("lightning-strand", 3, 1, "lightning-elem");
            yield return Visual("tumbling-branch", 128); // lives until it lands off the whirlwind's spiral (WhirlwindCarries ends it)
            yield return Visual("conversion-flash", 8);
            yield return Visual("hypnosis-flash", 16);
            yield return Visual("fireball-2", 16);
            yield return Visual("firestorm-smoke", 48, 12); // [P] four cycles, then it clears (it looped for ever)

            // Fire on the target cell's trees (BURN_CELL_OBSTACLES, 5). Burn cell obstacles: the cell's trees, plants and wood
            // piles become fire sceneries for 76 turns.
            yield return Steps("burn-cell-obstacles", 1, Step(0, BurnObstacles(null)));
            yield return Steps("burnt-fire-light", 1, Step(0, Cue("scenery-fire-76")));
            yield return Steps("water-hiss", 1, Step(0, Cue("water-hiss"))); // a fireball into water: sound 0x55

            // Blasts: the simple blast of lightning and fireballs (1), 3 turns over rings 2, 4, 5 cells, range 0x500; the much
            // simpler one: 1 turn, the centre cell, range 0x100, no buildings; the Blast spell (78): the simple blast with the
            // trail (lightning's too); the fireball's: with flee as well.
            int[] blastRings = { 2, 4, 5 };
            yield return Blast("simple-blast", blastRings, 0x500, personDamage, buildingDamage, friends, false, false);
            // A wrecked vehicle blowing up: the simple blast and its sound: 0x4d the boat, 0x4c the balloon.
            yield return Steps("boat-wreck", 1, Step(0, Cue("boat-wreck")), Step(0, Use("spawn-effect", ("effect", T("simple-blast")), ("at", T("target")))));
            yield return Steps("balloon-burst", 1, Step(0, Cue("balloon-burst")), Step(0, Use("spawn-effect", ("effect", T("simple-blast")), ("at", T("target")))));
            // A boathouse whose channel is shut (effect 83 boat-hut-repair): digs it down to the sea, then ends.
            yield return Steps("boat-hut-repair", 0, Step(0, Use("dig-channel"), every: 1));
            yield return Blast("much-simpler-blast", new[] { 0 }, 0x100, personDamage, 0, friends, false, false);
            yield return Blast("spell-blast", blastRings, 0x500, personDamage, buildingDamage, friends, false, true);
            yield return Blast("fireball-blast", blastRings, 0x500, personDamage, buildingDamage, friends, true, true);

            // Lightning: the bolt's flash 1,024 up, then 3 turns: up to LIGHTNING_NUM_KILLS + 1 people of the cell
            // electrocuted, any tribe's but the caster's shaman (not angels, not the shielded), the occupants it keeps on the
            // map included (the drum tower's guard); the cell's building set on fire, its trees too, else a fire on the ground
            // for 24 turns; a simple blast with the trail; the strands. A fire on the ground: the fire scenery object (5/10)
            // for its turns, its light 3/4 as the cue. Sizes in 1/16 of the fire object: lightning's 16, the firestorm's and
            // burnt obstacles' 0x20. A building's own fires (six fire sceneries at its shape points) are lit by Ignition, not
            // here.
            yield return GroundFire("ground-fire-24", 24, 16);
            yield return GroundFire("ground-fire-22", 22, 0x20);
            // The bolt's cloud (in the original: effect 0x20, life 8) at the bolt, 0x400 up: the bolt stands where the shot
            // ended, 0x600 short of the target towards the caster (the impact's origin), and its strands run from there down to
            // the target, where the kills, fire and blast happen.
            yield return Steps("lightning-bolt", 3, Step(0, Cue("lightning-cloud", 1024, "origin")), Step(0, Use("spawn-effect", ("effect", T("lightning")))));
            yield return Steps("lightning", 3,
                Step(0, Use("kill", ("targets", Sel("cell", 0, "any", notRoles: new[] { "angel-of-death" }, notOwnRoles: new[] { "shaman" },
                    notStatus: "shield", pick: "nearest", count: kills + 1, occupants: true)), ("death", T("electrocuted")), ("max", I(kills + 1)))),
                Step(0, Use("ignite", ("targets", Sel("cell", 0, "any", kinds: "buildings", footprint: true)))),
                Step(0, BurnObstacles("ground-fire-24")),
                Step(0, Use("spawn-effect", ("effect", T("spell-blast")))),
                Step(0, Cue("lightning-strand", 0, "origin"), every: 1, until: 2));

            // Status spells (in the original: the N nearest in the 3 × 3 cells): no look of their own; invisibility sounds 0x31
            // when it took on someone.
            string[] notSpecial = { "angel-of-death", "shaman", "wild" };
            const string ghostOrHypnotised = "ghost,hypnotised";
            yield return Steps("invisibility", 1, Step(0, Use("apply-status", ("targets", Sel("square", 1, "own", notRoles: new[] { "shaman" },
                notStatus: "invisible", pick: "nearest", count: invisible)), ("status", T("invisible")), ("cue", T("invisibility-sound")))));
            yield return Steps("shield", 1, Step(0, Use("apply-status", ("targets", Sel("square", 1, "own", notRoles: notSpecial, notStatus: "shield",
                forbid: ghostOrHypnotised, pick: "nearest", count: shielded, centre: "target-cell")), ("status", T("shield")))));
            yield return Steps("bloodlust", 1, Step(0, Use("apply-status", ("targets", Sel("square", 1, "own", notRoles: notSpecial, notStatus: "bloodlust",
                forbid: ghostOrHypnotised, pick: "nearest", count: bloodlust, centre: "target-cell")), ("status", T("bloodlust")))));

            // Hypnotism: centred on the target cell; its flash (sound 0x2a) from the first turn for its 16; at turn 5 enemy
            // ghosts vanish and up to 6 people of other tribes (not shaman, angel or wild, not invisible) change sides for
            // HYPNO_COUNT_X8 × 8 turns, dropping what they did; ends at turn 16. (The original's cure of own hypnotised people
            // needs their timer at 0, which never is while the status lasts: left out.)
            yield return Steps("hypnotism", 16,
                Step(5, Use("kill", ("targets", Sel("square", 1, "enemy,ally", require: "ghost", centre: "target-cell")))),
                Step(5, Use("apply-status", ("targets", Sel("square", 1, "enemy,ally,neutral", notRoles: notSpecial, forbid: "hidden,ghost",
                    pick: "nearest", count: hypnotised, centre: "target-cell")), ("status", T("hypnotised")), ("tribe", T("owner")))),
                Step(0, Use("spawn-effect", ("effect", T("hypnosis-flash")), ("at", T("target-cell")))));

            // Ghost army: 81 puffs of smoke inside the target cell at turn 1; at turn 5 copies of the highest-ranked own person
            // in the 3 × 3 cells (6 braves, 3 specialists, 1 shaman) within ±256, ghosts, at most 60 a tribe.
            yield return Steps("ghost-army", 6,
                Step(0, Cue("ghost-army-sound", at: "self")), // Sound 0xa8
                Step(1, Use("spawn-effect", ("effect", T("smoke")), ("at", T("target-cell")), ("count", I(81)), ("spread", I(255)))),
                Step(5, Use("spawn-units", ("rule", T("copy-highest-rank")), ("unit", T("brave")), ("status", T("ghost")), ("cap", I(60)))));

            // Convert: 18 turns; every 8 the nearest wild person in 5 × 5 cells joins while the tribe is below its maximum
            // population (200 people there) (in the original: a new brave, marked to walk home), and each conversion renews the
            // effect; every turn 4 sparkles (model 60) on a circle of 0x500 round the cell's centre, each in a random
            // direction, 24 below the effect, living 4 + rand & 3 turns. The original's computer got 7 × 7 and 22 turns; every
            // tribe gets the human's (same rules).
            yield return Steps("convert-wild", 18, Step(0, Cue("convert-wild-sound", at: "self")), // sound 0xb4
                Step(0, Use("convert", ("targets", Sel("square", 2, "wild", pick: "nearest", count: 1)), ("tribe", T("owner")),
                ("renew", B(true)), ("cue", T("conversion-flash")), ("becomes", T("brave")), ("goHome", B(true)),
                ("tribeCap", B(true))), every: 8),
                Step(0, Use("spawn-effect", ("effect", T("conversion-sparkle")), ("at", T("target-cell")), ("count", I(4)), ("ring", I(0x500))), every: 1));
            yield return Steps("conversion-sparkle", 1, Step(0, Use("cue", ("cue", T("conversion-sparkle")), ("at", T("target")), ("height", I(-0x18)),
                ("param", I(4)), ("roll", I(4)))));
            yield return Steps("place-wild", 1, Step(0, Use("spawn-units", ("unit", T("wild")), ("braves", I(1)), ("spread", I(0)))));

            // Teleport: the meteor at the first turn; at the 8th the caster's shaman leaves her building, 81 puffs of smoke in
            // the cell she leaves, she appears at the target cell's centre or the door of its building, if the effect stands at
            // 0x334 or higher; else the 9th from 0x268, the 10th from 0x19c, the 11th from 0xd0, the 12th at any height. (She
            // also boards a free vessel in the cell: vehicles come in F12 [P].)
            yield return Steps("teleport", 12, Step(0, Use("spawn-effect", ("effect", T("meteor")))),
                Teleport(7, 0x334), Teleport(8, 0x268), Teleport(9, 0x19c), Teleport(10, 0xd0), Teleport(11, 0));

            // Firestorm: FIRESTORM_DURATION turns; from the second, on every fourth a fireball falls straight down from 1,200
            // at speed 250 onto a point within ±1,536 of the target. Its impact: the explosion, a fire on land for 22 turns or
            // a splash on water, the building whose footprint holds the cell (map cell +4, not only its anchor cell) set on
            // fire whoever owns it (the 1.5 the same), and the full simple blast with flee and trail.
            yield return Steps("firestorm", read(DefinitionsImporter.Field("FIRESTORM_DURATION", ConstantUnit.Turns, 220)),
                Step(4, Use("launch-projectile", ("projectile", T("firestorm-fireball")), ("height", I(1200)), ("spread", I(1536)),
                    ("impact", T("sphere-explode-and-fire")), ("from", T("straight-down"))), every: 4));
            yield return Steps("sphere-explode-and-fire", 3, Step(0, Use("spawn-effect", ("effect", T("sphere-explode-firestorm")))),
                Step(0, Use("spawn-effect", ("effect", T("ground-fire-22")), ("ground", T("land")))),
                Step(0, Use("spawn-effect", ("effect", T("ww-dust")), ("ground", T("water")))),
                Step(0, Use("spawn-effect", ("effect", T("water-hiss")), ("ground", T("water")))),
                Step(0, Use("ignite", ("targets", Sel("cell", 0, "any", kinds: "buildings", footprint: true)))),
                Step(0, Use("spawn-effect", ("effect", T("fireball-blast")))));

            // The volcano's shots landing: the cell's trees burn (5), a smoke (3; the rock's a smoke cloud, 66), the simple
            // blast with the trail (the shot owner's), then explosion-3 (62; the rock's rock-explosion, 63).
            yield return Steps("volcano-fireball-impact", 1, Step(0, Use("spawn-effect", ("effect", T("burn-cell-obstacles")))),
                Step(0, Use("spawn-effect", ("effect", T("smoke")))), Step(0, Use("spawn-effect", ("effect", T("spell-blast")))),
                Step(0, Use("spawn-effect", ("effect", T("explosion-3")))));
            yield return Steps("volcano-rock-impact", 1, Step(0, Use("spawn-effect", ("effect", T("burn-cell-obstacles")))),
                Step(0, Use("spawn-effect", ("effect", T("smoke-cloud")))), Step(0, Use("spawn-effect", ("effect", T("spell-blast")))),
                Step(0, Use("spawn-effect", ("effect", T("rock-explosion")))));

            foreach (EffectDefinition hazard in Hazards(read))
            {
                yield return hazard;
            }

            foreach (EffectDefinition terrain in TerrainEffects(read))
            {
                yield return terrain;
            }

            foreach (EffectDefinition other in AngelAndRest(read))
            {
                yield return other;
            }

            foreach (EffectDefinition wave in SiteWaves())
            {
                yield return wave;
            }
        }

        // Plan F10.18–F10.19: the Angel of Death, the statue that wakes one, and the inventory effects no spell owns.
        private static IEnumerable<EffectDefinition> AngelAndRest(Func<ConstantField, int> read)
        {
            // Meteor 72: from 0x800 above sea level down 0x100 a turn with its 36 orbiters (the cue); landing (altitude <
            // ground + 2) it makes a ground shockwave 69, and again the next turn while it is within 0x200 under (two turns),
            // then it is deleted.
            yield return new EffectDefinition("meteor", 0, MeteorPhases(null, Step(0, Use("end-effect"))), anchor: "mover", mover: Fall());
            yield return Visual("sprite-circles", 16);
            // EXPLODE_BLDG_PARTIAL 14: lives no turn. The earthquake runs the same at once (shake-buildings actions).
            yield return new EffectDefinition("explode-bldg-partial", 1, new[]
            {
                new EffectPhaseDefinition(new[] { Step(0, Use("shed-wood", ShedOneWoodPile())) }),
            }, anchor: "follow");
            yield return Visual("fly-thingummy", 20, 4);
            yield return Visual("bldg-smoke", 4);
            yield return Visual("bldg-smoke-2-full", 16, 0, "bldg-smoke-2");
            yield return Visual("bldg-smoke-2-partial", 16, 0, "bldg-smoke-2");
            yield return Visual("bldg-damaged-smoke", 1); // one cue: the view keeps it 6,000 turns, growing and fading

            // Angel of Death: sound 0xac; the meteor 72 (sound 0xd9, the 36 orbiters) falls on the target; the turn it is gone
            // (after its two shockwaves) the angel of the caster's tribe (sound 0xd8) and the effect is deleted. Its life is
            // its unit activity (flying-hunter, behaviour.hunter: 2,500 turns, 40 victims).
            yield return new EffectDefinition("angel-of-death", 0, MeteorPhases("aod-cast", Step(0, Angel(0, false)), Step(0, Use("end-effect"))),
                anchor: "mover", mover: Fall());

            // Statue to angel (level effect 91): sound 0xc5 every 4th turn throughout. Turn 0: the angel 600 above the statue,
            // held (sub-state 10). Phase 1: the statue (scenery 5/9, head type 5: our gargoyle) takes its breakable look and
            // sheds its faces stage 3, 2, 1, one face index further each turn (2 faces, 3 on every 4th turn, slow, a smoke
            // each), the angel shaking ever more round the statue's heading + 0x400 (amplitude 5, +3 every 2nd turn, at most
            // 0xaa). Phase 2 (1 turn) and 3 (24 turns: the angel lifted, sound 0xb2): the angel's heading swings ±0x16. Phase
            // 4: the angel freed (then it splits into five), the statue used (object byte 5), the effect deleted.
            PieceArgs held = Sel("cell", 0, "any", roles: new[] { "angel-of-death" });
            PieceUse crack = Use("cue", ("cue", T("statue-crack")), ("at", T("target")), ("ageEvery", I(4)));
            PieceUse swing = Use("shake-heading", ("targets", held), ("mode", T("swing")), ("swing", I(0x16)));
            yield return new EffectDefinition("statue-to-aod", 0, new[]
            {
                new EffectPhaseDefinition(new[] { Step(0, Angel(600, true)), Step(0, crack) }),
                new EffectPhaseDefinition(new[]
                {
                    Step(0, crack, every: 1),
                    Step(0, Use("shake-heading", ("targets", held), ("mode", T("grow")), ("scenery", T(TriggerImport.StatueLook)), ("offset", I(0x400)),
                        ("start", I(5)), ("grow", I(3)), ("growEvery", I(2)), ("max", I(0xaa))), every: 1),
                    new EffectStepDefinition(PieceArgs.Of(0), 1, -1, 1, Use("break-faces", ("scenery", T(TriggerImport.StatueLook)), ("from", I(3)),
                        ("stages", I(3)), ("perTurn", I(2)), ("fourthTurn", I(3)), ("slow", B(true)), ("smoke", T("smoke"))), endsPhase: true),
                }),
                new EffectPhaseDefinition(new[] { Step(0, crack), Step(0, swing) }),
                new EffectPhaseDefinition(new[]
                {
                    Step(0, crack, every: 1, until: 23), Step(0, swing, every: 1, until: 23),
                    Step(0, Use("release-units", ("targets", held), ("step", T("lift")))), Step(0, Cue("statue-lift")),
                }),
                new EffectPhaseDefinition(new[]
                {
                    Step(0, crack), Step(0, Use("release-units", ("targets", held), ("step", T("free")))),
                    Step(0, Use("break-faces", ("scenery", T(TriggerImport.StatueLook)), ("finish", B(true)))), Step(0, Use("end-effect")),
                }),
            }, anchor: "follow");
        }

        // The angel, its victims dying "killed"; from a statue it is held.
        private static PieceUse Angel(int startHeight, bool statue) => Use("spawn-hunter", ("unit", T("angel-of-death")), ("startHeight", I(startHeight)),
            ("death", T("killed")), ("statue", B(statue)));

        // The meteor's fall (in the original: altitude 0x800; in the original: −0x100 a turn).
        private static PieceUse Fall() => Use("fall", ("from", I(0x800)), ("speed", I(0x100)));

        // Turn 0: the cast cue when given (the AOD effect's init: sound 0xac) and the meteor (sound 0xd9 and its orbiters);
        // then, once it is below ground + 2, a ground shockwave that turn and the next; the turn after (the meteor deleted) the
        // last steps.
        private static EffectPhaseDefinition[] MeteorPhases(string castCue, params EffectStepDefinition[] last)
        {
            PieceUse wave = Use("spawn-effect", ("effect", T("ground-shockwave")), ("at", T("self")));
            PieceUse meteor = Use("cue", ("cue", T("meteor")), ("at", T("self")));
            return new[]
            {
                // The fall sound 0xd9 is the angel's only; the teleport's meteor falls silent.
                new EffectPhaseDefinition(castCue == null ? new[] { Step(0, meteor) }
                    : new[] { Step(0, Use("cue", ("cue", T(castCue)), ("at", T("self")))), Step(0, meteor),
                        Step(0, Use("cue", ("cue", T("aod-fall")), ("at", T("self")))) }),
                new EffectPhaseDefinition(new[] { Step(0, wave), Step(1, wave) }, Use("on-ground", ("margin", I(2)))),
                new EffectPhaseDefinition(last),
            };
        }
    }
}
