using System;
using System.Collections.Generic;
using UnityEngine;

namespace Populous.Presentation.Effects
{
    /// <summary>
    /// Cue id → recipe (plan F10.3, D10), read from <c>Resources/Fx/effects.json</c>. Presentation data only: mods restyle with
    /// JSON and the simulation never knows what a cue looks like. A cue missing from the catalogue logs once and draws nothing.
    /// </summary>
    public sealed class EffectCueCatalogue
    {
        /// <summary>Resource path of the catalogue (without extension).</summary>
        public const string ResourcePath = "Fx/effects";

        private readonly Dictionary<string, EffectCueRecipe> _recipes = new Dictionary<string, EffectCueRecipe>(StringComparer.Ordinal);

        /// <summary>Recipes held.</summary>
        public int Count => _recipes.Count;

        /// <summary>Cue ids in the catalogue.</summary>
        public IEnumerable<string> Cues => _recipes.Keys;

        /// <summary>The recipe of a cue.</summary>
        public bool TryGet(string cue, out EffectCueRecipe recipe) => _recipes.TryGetValue(cue ?? string.Empty, out recipe);

        /// <summary>Loads the built-in catalogue (empty when the resource is missing).</summary>
        public static EffectCueCatalogue LoadFromResources()
        {
            TextAsset text = Resources.Load<TextAsset>(ResourcePath);
            return text == null ? new EffectCueCatalogue() : Parse(text.text);
        }

        /// <summary>Reads a catalogue; later entries of the same cue replace earlier ones (a mod overrides by id).</summary>
        /// <exception cref="FormatException">Not a catalogue, or an unknown visual kind or style.</exception>
        public static EffectCueCatalogue Parse(string json)
        {
            CatalogueDto dto = JsonUtility.FromJson<CatalogueDto>(json ?? string.Empty) ?? throw new FormatException("not an effect catalogue");
            var catalogue = new EffectCueCatalogue();
            catalogue.Merge(dto);
            return catalogue;
        }

        /// <summary>Adds the recipes of another catalogue's JSON, replacing cues with the same id.</summary>
        public void MergeJson(string json) => Merge(JsonUtility.FromJson<CatalogueDto>(json) ?? throw new FormatException("not an effect catalogue"));

        private void Merge(CatalogueDto dto)
        {
            foreach (CueDto cue in dto.cues ?? Array.Empty<CueDto>())
            {
                if (string.IsNullOrEmpty(cue.cue))
                {
                    throw new FormatException("a cue recipe has no cue id");
                }

                var recipe = new EffectCueRecipe
                {
                    Cue = cue.cue, Sound = Empty(cue.sound), WaterSound = Empty(cue.waterSound),
                    Sounds = cue.sounds != null && cue.sounds.Length > 0 ? cue.sounds : null, SoundOneIn = Math.Max(1, cue.soundOneIn),
                    SoundIfSilent = cue.soundIfSilent, LocalOnly = cue.localOnly,
                    RewardSounds = RewardSoundsOf(cue),
                };
                if (recipe.Sounds != null && Array.Exists(recipe.Sounds, string.IsNullOrEmpty))
                {
                    throw new FormatException("cue \"" + cue.cue + "\": an empty name in sounds");
                }

                foreach (VisualDto visual in cue.visuals ?? Array.Empty<VisualDto>())
                {
                    var parsed = new EffectVisual
                    {
                        Kind = ParseKind(visual.kind, cue.cue),
                        Asset = string.IsNullOrEmpty(visual.sprite) ? visual.preset : visual.sprite,
                        Turns = visual.turns,
                        Height = visual.height,
                        Absolute = visual.absolute,
                        Sink = visual.sink,
                        HeadingFromParam = visual.headingFromParam,
                        SpeedFromParam = visual.speedFromParam,
                        Scale = visual.scale <= 0 ? 100 : visual.scale,
                        Follow = visual.follow,
                        Style = ParseStyle(visual.style, cue.cue),
                        Strength = visual.strength,
                        Then = Empty(visual.then),
                        ThenTurns = visual.thenTurns,
                        Grow = visual.grow,
                        RandomFrame = visual.randomFrame,
                        WaterSprite = Empty(visual.waterSprite),
                        Count = visual.count,
                        Speed = visual.speed,
                        Life = visual.life,
                        LifeRoll = visual.lifeRoll,
                        Heading = visual.heading,
                        Pitch = visual.pitch,
                        RandomHeading = visual.randomHeading,
                        RandomPitch = visual.randomPitch,
                        Gravity = visual.gravity,
                        Rings = visual.rings,
                        ElevationStart = visual.elevationStart,
                        ElevationStep = visual.elevationStep,
                        Radius = visual.radius,
                        Step = visual.step,
                        Fall = visual.fall,
                        Ballistic = visual.ballistic,
                        Reveal = visual.reveal,
                        Emit = Empty(visual.emit),
                        EmitTurns = visual.emitTurns,
                        EmitSpeed = visual.emitSpeed,
                        Growth = visual.growth,
                        GrowthTurns = visual.growthTurns,
                        Steady = visual.steady,
                        TrailEnds = visual.trailEnds,
                        EmitOnGround = visual.emitOnGround,
                        LightEvery = visual.lightEvery,
                        Flicker = visual.flicker,
                        ScorchedSprite = Empty(visual.scorchedSprite),
                        TurnsFromParam = visual.turnsFromParam,
                        FramePerTurn = visual.framePerTurn,
                        Spacing = visual.spacing,
                        ToTarget = visual.toTarget,
                        Size = visual.size,
                        Jitter = visual.jitter,
                        Colour = Empty(visual.colour),
                        TribeSprite = visual.tribeSprite,
                        TribeFromParam = visual.tribeFromParam,
                        UnitPhase = visual.unitPhase,
                        ClockPhase = visual.clockPhase,
                        Lift = visual.lift != null && visual.lift.Length > 0 ? visual.lift : null,
                        BodyPixels = visual.bodyPixels,
                        Blink = visual.blink,
                        DepthPull = Math.Max(0f, visual.depthPull),
                        FrameLag = visual.frameLag,
                        TintSprites = visual.tintSprites != null && visual.tintSprites.Length > 0 ? visual.tintSprites : null,
                        StaticFrames = visual.staticFrames,
                        Snap = visual.snap,
                        CollapseAfter = visual.collapseAfter,
                        Variants = visual.variants != null && visual.variants.Length > 0 ? visual.variants : null,
                        DecorChance = visual.decorChance,
                        DecorOutOf = visual.decorOutOf,
                        Cells = visual.cells,
                        ScorchedFrom = visual.scorchedFrom,
                        TintFrom = visual.tintFrom != null && visual.tintFrom.Length > 0 ? visual.tintFrom : null,
                        TribeAssets = visual.tribeSprite ? TribeAssetsOf(string.IsNullOrEmpty(visual.sprite) ? visual.preset : visual.sprite) : null,
                    };
                    Check(parsed, cue.cue);
                    recipe.Visuals.Add(parsed);
                }

                _recipes[cue.cue] = recipe;
            }
        }

        // The fields a kind cannot draw without (a mod's typo fails at load, not as a silent default).
        private static void Check(EffectVisual visual, string cue)
        {
            if (visual.TintSprites != null && (visual.TintFrom == null || visual.TintFrom.Length != visual.TintSprites.Length))
            {
                throw new FormatException("cue \"" + cue + "\": tintSprites needs one tintFrom level each");
            }

            if (visual.ScorchedSprite != null && visual.ScorchedFrom <= 0)
            {
                throw new FormatException("cue \"" + cue + "\": scorchedSprite needs scorchedFrom");
            }

            if (visual.TribeFromParam && visual.TribeAssets == null)
            {
                throw new FormatException("cue \"" + cue + "\": tribeFromParam needs tribeSprite");
            }

            if (visual.Growth != 0 && visual.GrowthTurns <= 0)
            {
                throw new FormatException("cue \"" + cue + "\": growth needs growthTurns");
            }

            if (visual.LightEvery < 0)
            {
                throw new FormatException("cue \"" + cue + "\": lightEvery cannot be negative");
            }

            if (visual.Kind == EffectVisualKind.CellDecor)
            {
                if (visual.Cells < 0 || visual.Cells > 8)
                {
                    throw new FormatException("cue \"" + cue + "\": cell-decor needs cells, 0 … 8");
                }

                if (visual.ScorchedFrom <= 0)
                {
                    throw new FormatException("cue \"" + cue + "\": cell-decor needs scorchedFrom (the scorch level its cells go bare at)");
                }

                if (visual.Variants != null && (visual.DecorOutOf <= 0 || visual.DecorChance < 0))
                {
                    throw new FormatException("cue \"" + cue + "\": cell-decor variants need decorChance of decorOutOf");
                }
            }
        }

        private static string[] TribeAssetsOf(string asset)
        {
            var assets = new string[Populous.Core.Identity.TribeId.MaxTribes + 1];
            assets[0] = asset;
            for (int tribe = 1; tribe < assets.Length; tribe++)
            {
                assets[tribe] = asset + "-" + tribe.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }

            return assets;
        }

        private static EffectVisualKind ParseKind(string kind, string cue)
        {
            switch (kind)
            {
                case "sprite":
                    return EffectVisualKind.Sprite;
                case "particles":
                    return EffectVisualKind.Particles;
                case "model":
                    return EffectVisualKind.Model;
                case "decal":
                    return EffectVisualKind.Decal;
                case "terrain":
                    return EffectVisualKind.TerrainOverlay;
                case "light":
                    return EffectVisualKind.Light;
                case "shake":
                    return EffectVisualKind.Shake;
                case "orbit":
                    return EffectVisualKind.Orbit;
                case "ring":
                    return EffectVisualKind.Ring;
                case "column":
                    return EffectVisualKind.Column;
                case "bolt":
                    return EffectVisualKind.Bolt;
                case "swarm":
                    return EffectVisualKind.Swarm;
                case "tail":
                    return EffectVisualKind.Tail;
                case "puffs":
                    return EffectVisualKind.Puffs;
                case "jolt":
                    return EffectVisualKind.Jolt;
                case "cell-decor":
                    return EffectVisualKind.CellDecor;
                default:
                    throw new FormatException("cue \"" + cue + "\": unknown visual kind \"" + kind + "\"");
            }
        }

        private static string Empty(string value) => string.IsNullOrEmpty(value) ? null : value;

        // JsonUtility fills a missing nested object with an empty one: no list at all = no reward sounds (else every cue is silent).
        private static EffectRewardSounds RewardSoundsOf(CueDto cue)
        {
            EffectTimedSound[] spell = Timed(cue.rewardSounds?.spell, cue.cue);
            EffectTimedSound[] building = Timed(cue.rewardSounds?.building, cue.cue);
            EffectTimedSound[] other = Timed(cue.rewardSounds?.other, cue.cue);
            return spell == null && building == null && other == null ? null
                : new EffectRewardSounds { Spell = spell, Building = building, Other = other };
        }

        private static EffectTimedSound[] Timed(TimedSoundDto[] list, string cue)
        {
            if (list == null || list.Length == 0)
            {
                return null;
            }

            var result = new EffectTimedSound[list.Length];
            for (int i = 0; i < list.Length; i++)
            {
                if (string.IsNullOrEmpty(list[i].sound))
                {
                    throw new FormatException("cue \"" + cue + "\": a reward sound without a name");
                }

                result[i] = new EffectTimedSound { Sound = list[i].sound, AtMs = Math.Max(0, list[i].atMs), StopMs = Math.Max(0, list[i].stopMs) };
            }

            return result;
        }

        private static EffectStyle ParseStyle(string style, string cue)
        {
            switch (style)
            {
                case null:
                case "":
                    return EffectStyle.Any;
                case "original":
                    return EffectStyle.Original;
                case "enhanced":
                    return EffectStyle.Enhanced;
                default:
                    throw new FormatException("cue \"" + cue + "\": unknown style \"" + style + "\"");
            }
        }

        [Serializable]
        private sealed class CatalogueDto
        {
            public CueDto[] cues;
        }

        [Serializable]
        private sealed class CueDto
        {
            public string cue;
            public string sound;
            public string waterSound;
            public string[] sounds;
            public int soundOneIn;
            public bool soundIfSilent;
            public bool localOnly;
            public RewardSoundsDto rewardSounds;
            public VisualDto[] visuals;
        }

        [Serializable]
        private sealed class RewardSoundsDto
        {
            public TimedSoundDto[] spell;
            public TimedSoundDto[] building;
            public TimedSoundDto[] other;
        }

        [Serializable]
        private sealed class TimedSoundDto
        {
            public string sound;
            public int atMs;
            public int stopMs;
        }

        [Serializable]
        private sealed class VisualDto
        {
            public string kind;
            public string sprite;
            public string preset;
            public int turns;
            public int height;
            public bool absolute;
            public int sink;
            public bool headingFromParam;
            public bool speedFromParam;
            public int scale;
            public bool follow;
            public string style;
            public int strength;
            public string then;
            public int thenTurns;
            public bool grow;
            public bool randomFrame;
            public string waterSprite;
            public int count;
            public int speed;
            public int life;
            public int lifeRoll;
            public int heading;
            public int pitch;
            public bool randomHeading;
            public bool randomPitch;
            public bool gravity;
            public int rings;
            public int elevationStart;
            public int elevationStep;
            public int radius;
            public int step;
            public int fall;
            public bool ballistic;
            public bool reveal;
            public string emit;
            public int emitTurns;
            public int emitSpeed;
            public int growth;
            public int growthTurns;
            public bool steady;
            public bool trailEnds;
            public bool emitOnGround;
            public int lightEvery;
            public int flicker;
            public string scorchedSprite;
            public bool turnsFromParam;
            public bool framePerTurn;
            public int spacing;
            public int size;
            public int jitter;
            public string colour;
            public bool tribeSprite;
            public bool tribeFromParam;
            public bool unitPhase;
            public bool clockPhase;
            public int[] lift;
            public int bodyPixels;
            public int blink;
            public float depthPull;
            public int frameLag;
            public string[] tintSprites;
            public bool staticFrames;
            public bool snap;
            public bool toTarget;
            public int collapseAfter;
            public string[] variants;
            public int decorChance;
            public int decorOutOf;
            public int cells = -1; // absent: refused for a cell decor
            public int scorchedFrom;
            public int[] tintFrom;
        }
    }
}
