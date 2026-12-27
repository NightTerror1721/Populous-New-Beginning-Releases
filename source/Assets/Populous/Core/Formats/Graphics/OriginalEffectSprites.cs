using System.Collections.Generic;

namespace Populous.Formats.Graphics
{
    /// <summary>
    /// The effect sprites of the original to import: animated strips and fixed sprites of <c>hfx0-0.dat</c>, named as ours,
    /// with the 1.5 hardware renderer's per-pixel decode (§3).
    /// </summary>
    public static class OriginalEffectSprites
    {
        /// <summary>The sprite bank of the effects.</summary>
        public const string Bank = "hfx0-0.dat";

        /// <summary>The variant of plain palette colours (draw-table byte 0xF0).</summary>
        public const int PlainVariant = -16;

        /// <summary>The lowest variant drawn through a tint table.</summary>
        public const int FirstTintVariant = -15;

        /// <summary>Alpha of a ghost sprite: the 1.5's vertex colour 0x55ffffff.</summary>
        public const byte GhostAlpha = 0x55;

        /// <summary>
        /// The colour byte of tribes 1 … 8 (5-byte records, byte +3): 4, 0, 1, 3, 12, 13, 14, 11.
        /// </summary>
        public static readonly IReadOnlyList<int> TribeColourBytes = new[] { 4, 0, 1, 3, 12, 13, 14, 11 };

        /// <summary>
        /// Animated strips. Second stages are the next four sprites.
        /// </summary>
        public static readonly IReadOnlyList<OriginalEffectStrip> Strips = WithTribeStrips(new[]
        {
            new OriginalEffectStrip("smoke", 0x01, 0x13a, 4, PlainVariant, true, ghost: true),
            new OriginalEffectStrip("smoke-2", 0x01, 0x13e, 4, PlainVariant, true, ghost: true),
            new OriginalEffectStrip("lightning-elem", 0x01, 0x142, 4, PlainVariant, true, ghost: true),
            new OriginalEffectStrip("fireball", 0x1d, 0x460, 4, 15, true),
            new OriginalEffectStrip("fireball-2nd", 0x1d, 0x464, 4, 15, true),
            // The fireball shot's head and the lightning bolt's cloud (in the original: effect 0x20). The shot's tail draws
            // single frames of fireball-2nd (0x464 + k, frozen).
            new OriginalEffectStrip("fireball-head", 0x28, 0x463, 16, 15, true),
            new OriginalEffectStrip("lightning-cloud", 0x29, 0x551, 8, 15, true),
            // The lightning shot; its tail draws single frames 0x5a1 + k, frozen.
            new OriginalEffectStrip("lightning-shot-head", 0x29, 0x599, 8, 15, true),
            new OriginalEffectStrip("lightning-shot-tail", 0x29, 0x5a1, 4, 15, true),
            new OriginalEffectStrip("big-fire", 0x1e, 0x442, 9, 15, true),
            new OriginalEffectStrip("explosion-1", 0x1e, 0x44b, 9, 15, false),
            new OriginalEffectStrip("explosion-2", 0x1f, 0x454, 12, 15, false),
            new OriginalEffectStrip("ww-dust", 0x20, 0x480, 8, 4, true),
            // On scorched land (the cell's byte +6 above 0x7f) the dust takes variant −2.
            new OriginalEffectStrip("ww-dust-scorched", 0x20, 0x480, 8, -2, true),
            // The whirlwind's 16 elements: sprites 0x470 + ((clock − k) & 15), variant 4 (5 over water).
            new OriginalEffectStrip("ww-element", 0x22, 0x470, 16, 4, true),
            new OriginalEffectStrip("ww-element-water", 0x22, 0x470, 16, 5, true),
            // Over scorched land the bottom element takes its cell's tint (byte +6 0x80... 0xc8: -2, 0xc9... 0xd4: 3, from
            // 0xd5: -1) and the tints climb an element a turn.
            new OriginalEffectStrip("ww-element-scorched", 0x22, 0x470, 16, -2, true),
            new OriginalEffectStrip("ww-element-burnt", 0x22, 0x470, 16, 3, true),
            new OriginalEffectStrip("ww-element-ash", 0x22, 0x470, 16, -1, true),
            // Sprite circles (draw type 8): ring sprite 0x5ef + radius, radius 16 → 4 by −2 a turn, white.
            new OriginalEffectStrip("sprite-circle", 0x08, 0x5ef + 16, 7, PlainVariant, true, spriteStep: -2, mask: true),
            new OriginalEffectStrip("ww-dust-water", 0x20, 0x480, 8, 5, true),
            new OriginalEffectStrip("rock-debris", 0x25, 0x488, 20, 4, true),
            new OriginalEffectStrip("tumbling-branch", 0x26, 0x630, 9, PlainVariant, true),
            new OriginalEffectStrip("explosion-3", 0x27, 0x49c, 14, 15, false),
            new OriginalEffectStrip("rock-explosion", 0x28, 0x4aa, 16, 15, false),
            new OriginalEffectStrip("fireball-2", 0x28, 0x4e0, 16, 15, true),
            // The volcano's rock shot; its fireball (8/7) is the fireball strip (0x1d, 0x460).
            new OriginalEffectStrip("volcano-rock", 0x1d, 0x4e0, 4, 15, true),
            new OriginalEffectStrip("lava-gloop", 0x29, 0x500, 8, 15, true),
            new OriginalEffectStrip("sphere-explode", 0x2b, 0x4ba, 14, 0, true),
            new OriginalEffectStrip("smoke-cloud-constant", 0x2b, 0x4ba, 14, 1, true),
            new OriginalEffectStrip("smoke-cloud", 0x2c, 0x4c8, 16, 0, true),
            new OriginalEffectStrip("hypnosis-flash", 0x2c, 0x4f0, 16, 0, false),
            new OriginalEffectStrip("sparkle", 0x2c, 0x508, 16, 0, true),
            new OriginalEffectStrip("hut-birth", 0x29, 0x5a1, 8, 15, true),
            new OriginalEffectStrip("splash", 0x2c, 0x518, 16, 0, false, anchor: 20),
            new OriginalEffectStrip("conversion-flash", 0x2d, 0x4d8, 8, 0, false),
            new OriginalEffectStrip("small-sparkle", 0x2e, 0x50e, 6, 0, true),
            new OriginalEffectStrip("big-sparkle", 0x2f, 0x508, 4, 0, true),
            new OriginalEffectStrip("damaged-smoke", 0x30, 0x541, 16, 7, true),
            new OriginalEffectStrip("firestorm-smoke", 0x1f, 0x559, 12, 15, true),
            new OriginalEffectStrip("swamp-mist", 0x33, 0x626, 10, 0, true),
            // The found discovery's beam (a 4 × 4 light): 14 frames, variant 0; its groups 0–5 are the red, orange, white,
            // green, blue and yellow blocks.
            new OriginalEffectStrip("light-beam", 0x2b, 0x589, 14, 0, true),
            // Over the heads of people with a status: bloodlust sprites 0x5c6 + clock % 10, hypnotised 0x611 + clock % 11, both
            // through the tint table of variant 0.
            new OriginalEffectStrip("bloodlust", 0, 0x5c6, 10, 0, true),
            new OriginalEffectStrip("hypnotised", 0, 0x611, 11, 0, true),
            // The weak (health ≤ a quarter): sprites 0x5d1 + clock % 10, the same tint and place as bloodlust's.
            new OriginalEffectStrip("weak", 0, 0x5d1, 10, 0, true),
        });

        /// <summary>Id of the announcement sparkle strip (hfx 0x508, 6 frames) of a colour: 0 = untinted, 1 … 8 = the tribe's tint.</summary>
        public static string AnnounceSparkleStrip(int tribe) => "announce-sparkle-" + tribe.ToString(System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>Id of the announcement small sparkle strip (hfx 0x50e, 6 frames) of a colour: 0 = untinted, 1 … 8 = the tribe's tint.</summary>
        public static string AnnounceSmallSparkleStrip(int tribe) => "announce-spark-" + tribe.ToString(System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>
        /// Id of a ghost's vanishing flash strip (in the original: anim 0x2c / hfx 0x579, 16 frames, looping, 15 turns) of a
        /// colour: 0 = untinted (a neutral ghost: variant 0), 1 … 8 = the tribe's tint (<see cref="TribeTintVariant"/>). The
        /// cue picks it by its tribe (<c>tribeSprite</c>: the base id, then "-1" … "-8").
        /// </summary>
        public static string GhostVanishStrip(int tribe) =>
            tribe == 0 ? GhostVanishBase : GhostVanishBase + "-" + tribe.ToString(System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>The untinted ghost vanishing flash strip's id; the tribes' are it + "-1" … "-8".</summary>
        public const string GhostVanishBase = "ghost-vanish";

        /// <summary>Id of the announcement trail strip (hfx 0x13e … 0x141, by age, translucent).</summary>
        public const string AnnounceTrailStrip = "announce-trail";

        // The strips made once per tribe colour: the ghost's vanishing flash, and the HUD announcements' sprites: each sparkle
        // is drawn through the remap page of its colour (c = the tribe's colour byte − 2, 0 for untinted).
        private static OriginalEffectStrip[] WithTribeStrips(OriginalEffectStrip[] strips)
        {
            var all = new List<OriginalEffectStrip>(strips);
            for (int tribe = 0; tribe <= TribeColourBytes.Count; tribe++)
            {
                int variant = tribe == 0 ? 0 : TribeTintVariant(tribe);
                all.Add(new OriginalEffectStrip(AnnounceSparkleStrip(tribe), 0x2c, 0x508, 6, variant, true));
                all.Add(new OriginalEffectStrip(AnnounceSmallSparkleStrip(tribe), 0x2e, 0x50e, 6, variant, true));
            }

            for (int tribe = 0; tribe <= TribeColourBytes.Count; tribe++)
            {
                all.Add(new OriginalEffectStrip(GhostVanishStrip(tribe), 0x2c, 0x579, 16, tribe == 0 ? 0 : TribeTintVariant(tribe), true));
            }

            all.Add(new OriginalEffectStrip(AnnounceTrailStrip, 0x01, 0x13e, 4, PlainVariant, false, ghost: true));
            return all.ToArray();
        }

        /// <summary>
        /// The banks the shield is drawn from (the effect sprite bank: hfx0-0). Sprites 1538 … 1552 there are 32 × 16
        /// horizontal bands of tint indices 0x21 … 0x2d (group 2), not the person bank's tiny sprites of the same numbers.
        /// </summary>
        public static readonly IReadOnlyList<string> ShieldBanks = new[] { "hfx0-0.dat", "hfx1-0.dat" };

        /// <summary>
        /// The spell shield's 16 frames: effect-bank sprites 1538 … 1542 and back, twice. Imported once per tribe as
        /// <c>shield-1</c> … <c>shield-8</c>, tinted with <see cref="TribeTintVariant"/>.
        /// </summary>
        public static readonly IReadOnlyList<int> ShieldSprites = new[]
        {
            1538, 1539, 1540, 1541, 1542, 1541, 1540, 1539, 1538, 1539, 1540, 1541, 1542, 1541, 1540, 1539,
        };

        /// <summary>
        /// The tint variant of tribe <paramref name="tribe"/>'s (1 … 8) tinted effect sprites (shield, ghost flash,
        /// announcements): colour byte − 2, the draw's table 0x16040cd10 + (colour − 2) · 0x1000; with the sprites' group 2
        /// (indices 0x2_) the pixel takes the tribe colour's block (<see cref="DecodeTinted"/>): blue, red, orange, green,
        /// mint, purple, black, tan.
        /// </summary>
        public static int TribeTintVariant(int tribe) => TribeColourBytes[System.Math.Max(1, System.Math.Min(TribeColourBytes.Count, tribe)) - 1] - 2;

        /// <summary>
        /// Layers the 1.5 draws a frame: layer n shows frame k − n of the table with its sprite + 5 · n (1538…, 1543…, 1548…,
        /// all in the effect bank), each at its own lift: a short trail.
        /// </summary>
        public const int ShieldLayers = 3;

        /// <summary>Sprites between one shield layer and the next.</summary>
        public const int ShieldLayerSpriteStep = 5;

        /// <summary>Id of the shield strip of layer <paramref name="layer"/> (0 … 2) of tribe <paramref name="tribe"/> (1 … 8).</summary>
        public static string ShieldStrip(int layer, int tribe) =>
            (layer == 0 ? "shield" : "shield-layer-" + layer.ToString(System.Globalization.CultureInfo.InvariantCulture)) + "-"
            + tribe.ToString(System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>The tint table of world 0 (<c>data/al0-0.dat</c>, 64 KiB).</summary>
        public const string BlendTable = "al0-0.dat";

        /// <summary>The ghost table of world 0 (<c>data/ghost0-0.dat</c>, 64 KiB), the 1.5 keeps just before the tint table.</summary>
        public const string GhostTable = "ghost0-0.dat";

        /// <summary>The variant of each fixed sprite drawn through a tint table (the whirlwind element).</summary>
        public static readonly IReadOnlyDictionary<string, int> TintedFixed = new Dictionary<string, int>();

        /// <summary>The colour of the sprite circles: palette 130 (the 1.5 forces it), white in every world.</summary>
        public const int CircleColour = 130;

        /// <summary>
        /// The colour and alpha of a tinted pixel (table 0x16040cd10 + variant · 0x1000, variant 15 = 0): colour
        /// <c>table[variant · 4096 + (index | 15) · 256]</c>, i.e. the colour of block <c>variant + (index &gt;&gt; 4)</c>;
        /// reads below the tint table go into the ghost table before it (<paramref name="ghost"/>, may be null: then block 0),
        /// past it the last row [P: nothing uses it]. Alpha: (index &amp; 15) · 17 when the sprite has any index above 15
        /// (<paramref name="anyHigh"/>), else min(index · 32, 255).
        /// </summary>
        public static void DecodeTinted(byte index, int variant, bool anyHigh, byte[] tint, byte[] ghost, out byte colour, out byte alpha)
        {
            int v = variant == 15 ? 0 : variant;
            int offset = (v << 12) + ((index | 0x0F) << 8);
            if (offset < 0)
            {
                colour = ghost != null && ghost.Length + offset >= 0 ? ghost[ghost.Length + offset] : tint[0x0F00];
            }
            else
            {
                colour = tint[System.Math.Min(offset, tint.Length - 256)];
            }

            alpha = anyHigh ? (byte)((index & 0x0F) * 17) : (byte)System.Math.Min(index << 5, 255);
        }

        /// <summary>True when any pixel of <paramref name="sprite"/> has an index above 15 (picks the 1.5's alpha rule).</summary>
        public static bool HasHighIndex(OriginalSprite sprite)
        {
            for (int y = 0; y < sprite.Height; y++)
            {
                for (int x = 0; x < sprite.Width; x++)
                {
                    if (sprite.IsOpaque(x, y) && sprite.IndexAt(x, y) > 15)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>Discovery icon sprite of each spell id.</summary>
        public static readonly IReadOnlyDictionary<string, int> SpellIcons = new Dictionary<string, int>
        {
            ["blast"] = 1058, ["lightning"] = 1059, ["whirlwind"] = 1060, ["insect-plague"] = 1061, ["invisibility"] = 1062,
            ["hypnotism"] = 1063, ["firestorm"] = 1064, ["ghost-army"] = 1065, ["erosion"] = 1066, ["swamp"] = 1067, ["land-bridge"] = 1068,
            ["angel-of-death"] = 1069, ["earthquake"] = 1070, ["flatten"] = 1071, ["volcano"] = 1072, ["convert"] = 1073, ["armageddon"] = 1056,
            ["shield"] = 414, ["bloodlust"] = 415, ["teleport"] = 1074,
        };

        /// <summary>
        /// Discovery icon sprite of each building id (the record = the building's model: huts 0x433, tower 0x434, warrior
        /// 0x435, firewarrior 0x436, temple 0x437, spy 0x438, boathouse 0x439, balloon hut 0x43a).
        /// </summary>
        public static readonly IReadOnlyDictionary<string, int> BuildingIcons = new Dictionary<string, int>
        {
            ["hut"] = 0x433, ["hut-2"] = 0x433, ["hut-3"] = 0x433, ["tower"] = 0x434, ["warrior-training"] = 0x435,
            ["firewarrior-training"] = 0x436, ["temple"] = 0x437, ["spy-training"] = 0x438, ["boathouse"] = 0x439, ["balloon-hut"] = 0x43a,
        };

        /// <summary>
        /// Fixed sprites: the swamp reeds (0x219 + 0 … 11), the mana icon (0x420), the spells' discovery icons and the
        /// buildings' (<c>icon-building-</c> + id, <see cref="BuildingIcons"/>).
        /// </summary>
        public static IReadOnlyList<KeyValuePair<string, int>> Fixed { get; } = BuildFixed();

        private static IReadOnlyList<KeyValuePair<string, int>> BuildFixed()
        {
            var list = new List<KeyValuePair<string, int>>();
            for (int i = 0; i < 12; i++)
            {
                list.Add(new KeyValuePair<string, int>("reed-" + i.ToString("D2", System.Globalization.CultureInfo.InvariantCulture), 0x219 + i));
            }

            list.Add(new KeyValuePair<string, int>("mana-icon", 0x420));
            foreach (KeyValuePair<string, int> icon in SpellIcons)
            {
                list.Add(new KeyValuePair<string, int>("icon-" + icon.Key, icon.Value));
            }

            foreach (KeyValuePair<string, int> icon in BuildingIcons)
            {
                list.Add(new KeyValuePair<string, int>("icon-building-" + icon.Key, icon.Value));
            }

            return list;
        }
    }
}
