using System;
using System.Collections.Generic;
using Populous.Data.Definitions;
using Populous.Data.Pieces;
using Populous.Formats.Constants;

namespace Populous.Formats.Import
{
    /// <summary>
    /// Impact effects are kept only when the content defines them (each task of F10 adds its effects).
    /// </summary>
    public static class SpellImport
    {
        /// <summary>Tag of the spells a shield sends back.</summary>
        public const string ReboundableTag = "reboundable";

        // Per spell model 0 … 21: GUI button, sky shot, caster shot, impact effect models, rebound, cast message, message
        // turns, flags +27 (0x40 follow target, 0x80 no range ring). From the original table.
        private static readonly int[] Buttons = { 0, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 29, 28, 30, 31, 32, 33 };
        private static readonly int[] SkyShots = { 0, 2, 4, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2 };
        private static readonly int[] CasterShots = { 0, 1, 4, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1 };
        private static readonly bool[] Reboundable = { false, true, true, true, true, true, false, false, false, false, false, false, false, false, false, false, false, false, false, false, false, false };
        private static readonly int[] MessageTurns = { 0, 0, 0, 120, 360, 360, 0, 120, 360, 0, 360, 360, 360, 240, 360, 120, 720, 0, 0, 0, 0, 0 };
        // Per spell model: the cast cursor's no-sign offset over the icon.
        private static readonly int[] NoSignXs = { 0, 0, 11, 10, 13, 18, 14, 12, 14, 13, 15, 15, 14, 14, 12, 11, 15, 14, 12, 12, 13, 16 };
        private static readonly int[] NoSignYs = { 0, 0, 9, 8, 9, 8, 9, 10, 9, 10, 9, 9, 9, 9, 9, 10, 10, 9, 9, 8, 9, 10 };
        private static readonly int[] Flags27 = { 0x00, 0x42, 0x44, 0x45, 0x44, 0x40, 0x40, 0x40, 0x04, 0x40, 0x00, 0x04, 0x00, 0x04, 0x00, 0x00, 0x00, 0x40, 0x00, 0x40, 0x40, 0x80 };

        private const int LightningModel = 3;

        private static readonly int[][] Impacts =
        {
            new int[0], new[] { 5, 3, 39 }, new[] { 5, 3, 78, 38 }, new[] { 17 }, new[] { 20 }, new[] { 21 }, new[] { 13 }, new[] { 16 }, new[] { 22 },
            new[] { 12 }, new[] { 23 }, new[] { 18 }, new[] { 24 }, new[] { 19 }, new[] { 26 }, new[] { 31 }, new[] { 15 }, new[] { 73 }, new[] { 86 },
            new[] { 82 }, new[] { 87 }, new[] { 88 },
        };

        /// <summary>Projectile id of an original shot model (1 shaman bolt of light, 2 sky bolt, 3 lightning shot, 4 fireball), or null.</summary>
        public static string ProjectileId(int shotModel)
        {
            switch (shotModel)
            {
                case 1:
                    return "bolt-of-light";
                case 2:
                    return "sky-bolt";
                case 3:
                    return "lightning-shot";
                case 4:
                    return "fireball";
                default:
                    return null;
            }
        }

        /// <summary>The record of spell <paramref name="model"/> past its economy; impacts filtered to <paramref name="effects"/>.</summary>
        public static SpellDefinitionValues Values(int model, ICollection<string> effects)
        {
            var impact = new List<string>();
            foreach (int effectModel in Impacts[model])
            {
                string id = OriginalModels.EffectId(effectModel);
                if (id != null && effects.Contains(id))
                {
                    impact.Add(id);
                }
            }

            int flags = Flags27[model];
            return new SpellDefinitionValues
            {
                Slot = Math.Max(0, Buttons[model] - Buttons[2]),
                Targeting = model == 12 ? SpellTargeting.PointOnLand : SpellTargeting.Point,
                NeedsLandTarget = model == 12,
                BothEndsInRange = model == 12,
                CasterShot = model == LightningModel ? "lightning-bolt-of-light" : ProjectileId(CasterShots[model]),
                SkyShot = model == LightningModel ? "lightning-sky-bolt" : ProjectileId(SkyShots[model]),
                ImpactEffects = impact,
                Tags = Reboundable[model] ? new[] { ReboundableTag } : null,
                Announce = MessageTurns[model] > 0,
                AnnounceTurns = MessageTurns[model],
                FollowTarget = (flags & 0x40) != 0,
                HideRangeRing = (flags & 0x80) != 0,
                Icon = OriginalModels.SpellId(model),
                Cursor = OriginalModels.SpellId(model),
                NoSignX = NoSignXs[model],
                NoSignY = NoSignYs[model],
            };
        }

        /// <summary>
        /// The shots. Speeds per turn from the shots' inits (in the original: models 1 and 2 0x578, 3 1,000; in the original:
        /// fireball 1,000; the firestorm's 250; their looks with head, tail, light and smoke: cues fireball-shot and
        /// firestorm-shot); a sky shot starts at the absolute height 0xa80 + 0x60 (spellRules).
        /// </summary>
        public static IReadOnlyList<ProjectileDefinition> Projectiles() => new[]
        {
            new ProjectileDefinition("bolt-of-light", 0x578, 0x60, 0, 0, "bolt-of-light"),
            new ProjectileDefinition("sky-bolt", 0x578, 0x60, 0, 0, "bolt-of-light"),
            // The lightning shot (model 3) flies to 0x600 short of the target, towards the caster.
            new ProjectileDefinition("lightning-shot", 1000, 0x60, 0x400, 0, "lightning-shot", 0x600),
            // The lightning shot (model 3) above is never launched by a spell.
            new ProjectileDefinition("lightning-bolt-of-light", 0x578, 0x60, 0x400, 0, "bolt-of-light", 0x600),
            new ProjectileDefinition("lightning-sky-bolt", 0x578, 0x60, 0x400, 0, "bolt-of-light", 0x600),
            new ProjectileDefinition("fireball", 1000, 0x60, 0, 0, "fireball-shot"),
            new ProjectileDefinition("firestorm-fireball", 250, 0, 0, 0, "firestorm-shot"),
            // The volcano's lobbed shots (8/7 fireball, 8/8 rock): their speed is drawn per shot (lob-shots), the number here
            // is its least; their looks and launch sound 0xbc are the flight cues.
            new ProjectileDefinition("volcano-fireball", 0x60, 0, 0, 0, "volcano-fireball-shot"),
            new ProjectileDefinition("volcano-rock", 0x60, 0, 0, 0, "volcano-rock-shot"),
        };

        // The 1.5's animation clock (in the original: elapsed ms × 0.03, at most 4 ticks a frame).
        private const int SoulFramesPerSecond = 30;

        /// <summary>
        /// How people die (plan F10.5). A wild person or one at or under a point that is not land goes straight to substate 3.
        /// </summary>
        public static IReadOnlyList<DeathDefinition> Deaths() => new[]
        {
            // The soul thing's clips move on the 30 Hz animation clock, not a frame a turn.
            new DeathDefinition("killed", 4, "fall", then: "corpse", afloat: "soul", soul: true, framesPerSecond: SoulFramesPerSecond),
            // Lightning: 18 turns electrocuted (brave … firewarrior BRAVE_ELECTRIC 166, the shaman her run 26), still moving,
            // then state 3, dying the usual way.
            new DeathDefinition("electrocuted", 18, "electrocuted", "electrocuted", then: "killed", thrown: true, poseDelay: 2),
            // Going under the sea (DrowningActivity).
            new DeathDefinition("drowned", 2, then: "killed"),
            new DeathDefinition("burnt", 32, null, "big-fire", then: "killed"),
            new DeathDefinition("crushed", 1, then: "killed"),
            // The swamp (state 27): the drown anims (in the original: 156 … 160, the shaman 26), no splash, no sound.
            new DeathDefinition("swamp-drowned", 2, "drown", then: "killed"),
            // The soul.
            new DeathDefinition("corpse", 128, "lay", then: "soul-rise", soul: true, ground: true, framesPerSecond: SoulFramesPerSecond),
            new DeathDefinition("soul-rise", 3, "rise", then: "soul", soul: true, waterEffect: "splash", framesPerSecond: SoulFramesPerSecond),
            new DeathDefinition("soul", 32, "rise", then: "soul-hidden", soul: true, hold: true, rise: 0x28, fade: 0xff - 0x55, fallback: "fly", fallbackSpin: 0x5b,
                dropWood: 0x200, framesPerSecond: SoulFramesPerSecond),
            new DeathDefinition("soul-hidden", 300, soul: true, hidden: true, reborn: true),
        };

        /// <summary>
        /// The statuses of the spells (plan F10.4): durations are <c>*_COUNT_X8</c> × 8 turns. The shield stops all but forced
        /// damage. Bloodlust: fight damage × BLOODLUST_DAMAGE_X, damage taken &gt;&gt; BLOODLUST_HEALTH_X and the shaman's
        /// blast recharge &gt;&gt; BLOODLUST_SW_BLAST_X — shifts, as toughness and blast percents of 100 &lt;&lt; x.
        /// </summary>
        internal static IReadOnlyList<StatusDefinition> Statuses(Func<ConstantField, int> read)
        {
            int Turns(string name, int exeDefault) => 8 * read(DefinitionsImporter.Field(name, ConstantUnit.TurnsTimes8, exeDefault));
            int Times(string name, int exeDefault) => 100 * read(DefinitionsImporter.Field(name, ConstantUnit.Count, exeDefault));
            int Shift(string name, int exeDefault) => 100 << Math.Min(16, read(DefinitionsImporter.Field(name, ConstantUnit.Count, exeDefault)));
            return new[]
            {
                // Running out: sound 0x35 at the person.
                new StatusDefinition("invisible", Turns("INVISIBLE_COUNT_X8", 180), new[] { new StatusModifierDefinition("hidden-from-others") },
                    cue: "invisible", endActions: new[]
                    {
                        new PieceUse("cue", PieceArgs.ObjectOf(("cue", PieceArgs.Of("invisibility-off")), ("at", PieceArgs.Of("target")))),
                    }),
                new StatusDefinition("shield", Turns("SHIELD_COUNT_X8", 180), new[]
                {
                    new StatusModifierDefinition("rebound", tags: new[] { ReboundableTag }),
                    new StatusModifierDefinition("spell-shield"),
                }, cue: "shield"),
                new StatusDefinition("bloodlust", Turns("BLOODLUST_COUNT_X8", 90), new[]
                {
                    new StatusModifierDefinition("damage", Times("BLOODLUST_DAMAGE_X", 2)),
                    new StatusModifierDefinition("toughness", Shift("BLOODLUST_HEALTH_X", 1)),
                    new StatusModifierDefinition("blast", Shift("BLOODLUST_SW_BLAST_X", 2)),
                    new StatusModifierDefinition("not-preachable"),
                }, cue: "bloodlust"),
                new StatusDefinition("hypnotised", Turns("HYPNO_COUNT_X8", 25), new[] { new StatusModifierDefinition("owner-override") }, cue: "hypnotised"),
                new StatusDefinition("ghost", 0, new[] { new StatusModifierDefinition("ghost"), new StatusModifierDefinition("no-mana") }, cue: "ghost"),
            };
        }

        /// <summary>
        /// The level and system effects: reveal-fog-area (the 1.5's Reveal Fog Area: piece reveal-fog, F13.12) and
        /// clear-cell-things (F10.2), fill-one-shots (F10.6), and the worship sites' reward-preview and reward-reveal (F10.7:
        /// icon over the site, hidden after 6 turns, the rewards granted at 82).
        /// </summary>
        public static IReadOnlyList<EffectDefinition> Effects()
        {
            EffectStepDefinition Step(PieceArgs at, PieceUse use) => new EffectStepDefinition(at, 0, -1, 0, use);
            PieceUse Cue(string cue, string param = null) => new PieceUse("cue", param == null
                ? PieceArgs.ObjectOf(("cue", PieceArgs.Of(cue)))
                : PieceArgs.ObjectOf(("cue", PieceArgs.Of(cue)), ("param", PieceArgs.Of(param))));
            var rewards = new EffectParamDefinition("rewards", "actions", null, true);
            return new[]
            {
                new EffectDefinition("reveal-fog-area", 0, new[] { new EffectPhaseDefinition(new[] { Step(PieceArgs.Of(0), new PieceUse("reveal-fog")) }) }),
                new EffectDefinition("place-shaman", 0, new[]
                {
                    new EffectPhaseDefinition(new[] { Step(PieceArgs.Of(0), Cue("sphere-explode-1")) }), // 0x6b: ShamanLife, on the shaman
                }),
                new EffectDefinition("clear-cell-things", 0, new[] { new EffectPhaseDefinition(new[] { Step(PieceArgs.Of(0), new PieceUse("clear-cell")) }) }),
                new EffectDefinition("fill-one-shots", 0, new[]
                {
                    new EffectPhaseDefinition(new[] { Step(PieceArgs.Of(0), new PieceUse("fill-charges", PieceArgs.ObjectOf(("tribe", PieceArgs.Of("owner"))))) }),
                }),
                new EffectDefinition("reward-preview", int.MaxValue, new[] { new EffectPhaseDefinition(new[] { Step(PieceArgs.Of(0), Cue("reward-icon", "$rewards")) }) },
                    new[] { rewards }),
                new EffectDefinition("reward-reveal", 0, new[]
                {
                    new EffectPhaseDefinition(new[]
                    {
                        Step(PieceArgs.Of(0), Cue("reward-found", "$rewards")),
                        Step(PieceArgs.Of("$revealTurns"), Cue("reward-hide")),
                        Step(PieceArgs.Of("$revealTurns"), Cue("reward-announce", "$rewards")),
                        Step(PieceArgs.Of("$grantTurns"), new PieceUse("run-actions",
                            PieceArgs.ObjectOf(("actions", PieceArgs.Of("$rewards")), ("tribe", PieceArgs.Of("beneficiary"))))),
                    }),
                }, new[] { rewards, new EffectParamDefinition("revealTurns", "int", PieceArgs.Of(6)), new EffectParamDefinition("grantTurns", "int", PieceArgs.Of(82)) },
                    "follow"),
            };
        }
    }
}
