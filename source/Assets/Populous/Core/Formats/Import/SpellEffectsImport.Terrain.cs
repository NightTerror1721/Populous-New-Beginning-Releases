using System;
using System.Collections.Generic;
using Populous.Data.Definitions;
using Populous.Data.Pieces;
using Populous.Formats.Constants;

namespace Populous.Formats.Import
{
    // The terrain spells' effects (part of SpellEffectsImport).
    internal static partial class SpellEffectsImport
    {
        // Plan F10.16–F10.17: the spells that move the land, the landscape tools, lava, Atlantis.
        private static IEnumerable<EffectDefinition> TerrainEffects(Func<ConstantField, int> read)
        {
            yield return Visual("sparkle", 16);
            yield return Visual("small-sparkle", 6);
            yield return Visual("big-sparkle", 4);
            yield return Visual("orbiter", 15, 4);
            yield return Visual("rein-rock-debris", 20);
            yield return Visual("rock-explosion", 16);
            yield return Visual("lava-gloop", 8);
            yield return Visual("smoke-cloud", 16);
            yield return Visual("smoke-cloud-constant", int.MaxValue, 14);
            // Ground shockwave: a wave of rings through the land over 9 turns, sound 0xda.
            yield return Steps("ground-shockwave", 9, Step(0, Use("terrain-ripple", ("amplitude", I(64)), ("decay", I(8)), ("turns", I(9))), every: 1),
                Step(0, Cue("ground-shockwave")));

            // Flatten: 15 turns; the points of the round rings 0 … 3 (MWSEARCH, 45 points) round the target's cell within 380
            // of the target (growing by 5,120 over the 15 turns) move towards the target's height, the cells within 6
            // refreshed; sound 0xae at init. Its 32 sparkles (model 60, forced to state 11) and their trail of small sparkles
            // (model 61) and 7 lights touch nothing, so they are the cue's look (a ring growing 0 → 4,778 and turning 91 a
            // turn); no random draws.
            yield return Steps("flatten", 15, Step(0, Use("cue", ("cue", T("flatten")), ("at", T("self")))),
                Step(0, Use("terrain-flatten", ("radius", I(380)), ("grow", I(5120)), ("turns", I(15)), ("rings", I(3)), ("refresh", I(6))), every: 1));
            // The building-site flatten step (effect 6) [P]: 8 turns over the target's 3 × 3.
            yield return Steps("flatten-land", 8, Step(0, Use("terrain-flatten", ("radius", I(724)), ("grow", I(0)), ("turns", I(8)), ("rings", I(1)),
                ("refresh", I(2))), every: 1));

            // Land bridge: the effect stands at the caster's launch point and its target is the spell's target; at init its
            // sounds 0xab and 0x29 at the caster; never drawn, no light. Counter 1 sets the line up (from the caster to the
            // target, slopes computed once), counters 2 … 63 (LAND_BRIDGE_DURATION − 1) raise it, 4 points wide, each point at
            // least 90 and at most 256 (LAND_BRIDGE_MAX_CHANGE) away, ÷ (64 − counter), each with its smoke (model 3, life 2)
            // every turn; deleted after counter 63.
            int bridge = read(DefinitionsImporter.Field("LAND_BRIDGE_DURATION", ConstantUnit.Turns, 64));
            yield return new EffectDefinition("land-bridge", bridge, new[]
            {
                new EffectPhaseDefinition(new[]
                {
                    Step(0, Use("cue", ("cue", T("land-bridge")), ("at", T("self")))),
                    Step(0, Use("cue", ("cue", T("land-bridge-rumble")), ("at", T("self")))),
                    Step(1, Use("terrain-raise-line", ("duration", I(bridge)),
                        ("maxChange", I(read(DefinitionsImporter.Field("LAND_BRIDGE_MAX_CHANGE", ConstantUnit.Height, 256)))), ("minHeight", I(90)),
                        ("width", I(4)), ("pointCue", T("land-bridge-smoke")), ("refresh", I(2))), every: 1),
                }),
            }, anchor: "origin");

            // Erosion: life 64, decremented before each update and deleted at 0, so 63 updates (turns 1 … 63); each plays its
            // sound 0xa9 when none is playing (the swamp's gurgle pattern), then the patch of radius 4 around the target's cell
            // moved −2 … +1 on each axis erodes. Invisible (no draw, no light).
            yield return Steps("erosion", 64, Step(1, Use("cue", ("cue", T("erosion-sound")), ("at", T("self"))), every: 1),
                Step(1, Use("terrain-erode", ("radius", I(4)), ("spread", I(2))), every: 1));

            // The landscape tools (effects 44–50) [P shapes and sizes]: raise / lower at once, the others over 30 turns.
            yield return Steps("raise-land", 1, Step(0, Use("terrain-raise-disc", ("radius", I(1536)), ("amount", I(128)))));
            yield return Steps("lower-land", 1, Step(0, Use("terrain-lower-disc", ("radius", I(1536)), ("amount", I(128)))));
            yield return Steps("hill", 30, Step(0, Use("terrain-hill", ("radius", I(2048)), ("amount", I(256)), ("turns", I(30))), every: 1));
            yield return Steps("valley", 30, Step(0, Use("terrain-valley", ("radius", I(2048)), ("amount", I(256)), ("turns", I(30))), every: 1));
            yield return Steps("rise", 30, Step(0, Use("terrain-rise", ("radius", I(2048)), ("amount", I(256)), ("turns", I(30))), every: 1));
            yield return Steps("dip", 30, Step(0, Use("terrain-dip", ("radius", I(2048)), ("amount", I(256)), ("turns", I(30))), every: 1));
            yield return Steps("place-tree", 1, Step(0, Use("place-trees", ("tree", T("tree-1")), ("count", I(5)), ("spread", I(1024)))));

            // Lava is the cell's code on destroyed land (LavaLand). LAVA_SQUARE 40: code 0xc4, cooling 2 a turn to 0x7f (about
            // 35 turns, then it ends), burning while above 0x9f; never drawn. LAVA_FLOW 34: 192 turns running downhill (radius
            // 3 growing, volume cap 0x20000, loop sound 0xb5, a spark 1 in 128 per lava point: ww-dust or lava-gloop), then 16
            // cooling (−8 above 0x7f; the sound stops at 8) and a queued scorch region. The earthquake's flows get 192 ÷ 8 = 24
            // turns.
            PieceUse LavaFlow(int turns) => Use("lava-flow", ("turns", I(turns)), ("radius", I(3)), ("volumeCap", I(0x20000)), ("coolTurns", I(16)),
                ("loopStop", I(8)), ("loopCue", T("lava-flow-loop")), ("sparkOneIn", I(128)), ("spark", T("ww-dust")), ("otherSpark", T("lava-gloop")),
                ("death", T("burnt")));
            yield return new EffectDefinition("lava-square", 64, new[]
            {
                new EffectPhaseDefinition(new[] { Step(0, Use("lava-cell", ("start", I(0xc4)), ("cool", I(2)), ("floor", I(0x7f)), ("hot", I(0x9f)),
                    ("death", T("burnt"))), every: 1) }),
            });
            yield return Steps("lava-flow", 192 + 16 + 2, Step(0, LavaFlow(192), every: 1));
            yield return Steps("quake-lava-flow", 24 + 16 + 2, Step(0, LavaFlow(192 / 8), every: 1));

            // Earthquake: 120 turns, never drawn; its side is drawn at init. Every turn the rumble (0xad, while none plays) and
            // the shake (tri = the turns from the nearer end: 0 … 181 at turn 60; the cue's look). At turns 24, 56, 88 (life &
            // 0x1f = 0) each building of the 16 × 16 cells cx − 8 … cx + 7 (z rows) but the vault, 20 in 128: everyone out,
            // then effect 14: one wood pile, −100 wood (the stage follows; none left it vanishes), the lost stage's faces fly
            // off on their own and sound 0x12 when the stage changed. At turn 60 sound 0x15 and the fault (terrain-fault): the
            // block sinks, a smoke where each point was, lava squares on the strip's land, up to 2 flows of 24 turns, the strip
            // queued as a scorch region. The original only: the EAX reverb presets (not done).
            yield return new EffectDefinition("earthquake", 120, new[]
            {
                new EffectPhaseDefinition(new[]
                {
                    Step(0, Use("cue", ("cue", T("earthquake-shake")), ("at", T("self")))),
                    Step(1, Use("cue", ("cue", T("earthquake-rumble")), ("at", T("self"))), every: 1),
                    Step(24, Use("shake-buildings", ("targets", Sel("block", 8, "any", kinds: "buildings")), ("chance", I(20)), ("outOf", I(128)),
                        ("skip", T("vault-of-knowledge")), ("actions", PieceArgs.ListOf(UseArgs("shed-wood", ShedOneWoodPile())))), every: 32),
                    Step(60, Use("cue", ("cue", T("earthquake-fault")), ("at", T("self")))),
                    Step(60, Use("terrain-fault", ("radius", I(4096)), ("depth", I(600)), ("edge", T("lava-square")), ("flow", T("quake-lava-flow")),
                        ("flowChance", I(50)), ("side", T("$side")), ("pointCue", T("smoke")), ("scorch", B(true)), ("refresh", I(10)))),
                }),
            }, new[] { new EffectParamDefinition("side", "int", roll: 4) });

            // Volcano: 160 turns, never drawn. Every turn its rumble (0xaf, while none plays) and the shake (sin_t[(tri · 512)
            // / 160] · 128 >> 16: 0 … 90 at turn 80; the cue's look); at turn 80 sound 0xb0. Turns 81 … 139 (i = turn − 80):
            // the cone over 14 × 14 points (2,560 across, the rim at 1,280, the crater's cosine lip 640, 1 / (60 − i) of the
            // way), the 15 × 15 cells refreshed; rocks (5/13) at 105 … 130 at 1,536 … 2,558 anywhere in their cell, even on the
            // sea; the shots at 115 … 139 from ≤ 254 of the centre (2 in 8: up to 7 fireballs 8/7, 2 in 8: one rock 8/8 100
            // higher); lava gloops (64) at 120 … 139 within 254. At turn 110 every person of the 6 × 6 cells cx − 3 … cx + 2
            // (any tribe, wild, hidden, ghosts; not those inside; not the caster's shaman) set on fire, their buildings
            // explode, the lava flow (34) starts at the centre (effect 35 is deleted at its init: nothing). Turns 110 … 139 the
            // lava plug: the centre's point and its 8 neighbours rise to (turn − 110) · 944 / 30 as lava. The original only:
            // the EAX reverb presets (not done).
            yield return Steps("volcano", 160,
                Step(0, Use("cue", ("cue", T("volcano-shake")), ("at", T("self")))),
                Step(1, Use("cue", ("cue", T("volcano-rumble")), ("at", T("self"))), every: 1),
                Step(80, Use("cue", ("cue", T("volcano-erupt")), ("at", T("self")))),
                Step(81, Use("terrain-cone", ("half", I(7)), ("outer", I(2560)), ("rim", I(1280)), ("lip", I(640)), ("turns", I(59)), ("refresh", I(7))),
                    every: 1, until: 139),
                Step(105, Use("rubble", ("scenery", T("rock")), ("min", I(1536)), ("max", I(2558)), ("anywhereInCell", B(true)), ("landOnly", B(false))),
                    every: 1, until: 130),
                Step(115, Use("lob-shots", ("small", T("volcano-fireball")), ("smallImpact", T("volcano-fireball-impact")), ("big", T("volcano-rock")),
                    ("bigImpact", T("volcano-rock-impact")), ("roll", I(8)), ("smallBelow", I(2)), ("bigBelow", I(4)), ("smallCount", I(8)),
                    ("bigLift", I(100)), ("startRange", I(128)), ("startStep", I(2))), every: 1, until: 139),
                Step(120, Use("spawn-effect", ("effect", T("lava-gloop")), ("polarRange", I(128)), ("polarStep", I(2))), every: 1, until: 139),
                Step(110, Use("spawn-effect", ("effect", T("lava-flow")))),
                Step(110, Use("ignite", ("targets", Sel("block", 3, "any", notOwnRoles: new[] { "shaman" }, seeHidden: true, forbid: "inside")))),
                Step(110, Use("destroy-buildings", ("targets", Sel("block", 3, "any", kinds: "buildings")))),
                Step(110, Use("lava-rise", ("height", I(944)), ("turns", I(30)), ("centreHeat", I(10)), ("pointHeat", I(16)), ("size", I(1))),
                    every: 1, until: 139));

            // Atlantis (level effects 89 / 90): save a 25 × 25 area and sink it; raise it back over 275 turns.
            yield return Steps("atlantis-set", 1, Step(0, Use("atlantis-set", ("size", I(25)))));
            yield return Steps("atlantis-invoke", 275, Step(0, Use("atlantis-invoke", ("turns", I(275))), every: 1), Step(0, Cue("quake-shake"), every: 16));
        }
    }
}
