namespace Populous.Presentation.Effects
{
    /// <summary>One visual of a cue: what to draw, for how long, where and how big.</summary>
    public sealed class EffectVisual
    {
        /// <summary>Kind.</summary>
        public EffectVisualKind Kind;

        /// <summary>Sprite strip, particle preset, model or decal name.</summary>
        public string Asset;

        /// <summary>Turns it shows (0 = the strip's frames, or while it follows something).</summary>
        public int Turns;

        /// <summary>Height above the cue point, in height units.</summary>
        public int Height;

        /// <summary>
        /// <see cref="Height"/> (plus the cue's own height) is above sea level, not above the cue point and its effect (the
        /// meteor starts at 0x800 whatever the land).
        /// </summary>
        public bool Absolute;

        /// <summary>
        /// Orbit: how far below the land + 2 the falling centre goes before it lands and the sprites fly off (the meteor:
        /// 0x200, so it lives two turns under); 0 = it lands at ground + 2.
        /// </summary>
        public int Sink;

        /// <summary>Particles: the thrust heading is the cue's param (a hunter's breath flies along its body).</summary>
        public bool HeadingFromParam;

        /// <summary>
        /// Particles: the cue's param, when above 0, is the thrust speed instead of <see cref="Speed"/> (the guard post smoke).
        /// </summary>
        public bool SpeedFromParam;

        /// <summary>Size percent (100 = the sprite's own pixels).</summary>
        public int Scale = 100;

        /// <summary>Follow the cue's effect (or the unit of a status) while it lives.</summary>
        public bool Follow;

        /// <summary>Style it belongs to.</summary>
        public EffectStyle Style;

        /// <summary>Strength of a shake or a light.</summary>
        public int Strength;

        /// <summary>The strip shown next (the original's second stage), for <see cref="ThenTurns"/> turns.</summary>
        public string Then;

        /// <summary>Turns of the next stage.</summary>
        public int ThenTurns;

        /// <summary>The sprite grows from 1/16 to full size and shrinks over its last 16 turns.</summary>
        public bool Grow;

        /// <summary>Starts at a random frame of its strip.</summary>
        public bool RandomFrame;

        /// <summary>The strip used instead when the cue point is on water (the whirlwind's spray).</summary>
        public string WaterSprite;

        /// <summary>The strip used instead on land scorched at <see cref="ScorchedFrom"/> or more (the whirlwind's
        /// dust).</summary>
        public string ScorchedSprite;

        /// <summary>The cue's param, when above 0, gives the turns (the damaged buildings' smoke lives 6,000 + 0 … 255).</summary>
        public bool TurnsFromParam;

        /// <summary>One frame of the strip a game turn instead of the 30-a-second clock (the sprite circles' radius).</summary>
        public bool FramePerTurn;

        /// <summary>Column: units between two elements (0x5a); bolt: points (9); swarm: dots a cluster (6).</summary>
        public int Spacing;

        /// <summary>Bolt: from the cue point's height down to the cue's effect's target on the ground (lightning), not straight
        /// down.</summary>
        public bool ToTarget;

        /// <summary>Column: the top element's scale /256 (0x200, element k: this / (k + 1)); bolt and swarm: dot or line width in pixels.</summary>
        public int Size;

        /// <summary>Column: the sideways step of each element from the one above (±20); bolt: zigzag reach (200); swarm: cluster spread (256).</summary>
        public int Jitter;

        /// <summary>Bolt and swarm: colour as RGBA hex ("ffffffc8" = the 1.5's strand white at 200).</summary>
        public string Colour;

        /// <summary>Sprites a burst, an orbit ring or a ring makes.</summary>
        public int Count;

        /// <summary>Thrust speed of moving sprites (units a turn).</summary>
        public int Speed;

        /// <summary>Turns a moving sprite lives (plus <see cref="LifeRoll"/>).</summary>
        public int Life;

        /// <summary>Random extra turns: life = <see cref="Life"/> + roll % this (0 = none).</summary>
        public int LifeRoll;

        /// <summary>Heading of the thrust, 0 … 2,047 (ignored when <see cref="RandomHeading"/>).</summary>
        public int Heading;

        /// <summary>Pitch of the thrust, 0 = straight up (ignored when <see cref="RandomPitch"/>).</summary>
        public int Pitch;

        /// <summary>Each sprite of a burst takes a random heading.</summary>
        public bool RandomHeading;

        /// <summary>Each sprite of a burst takes a random pitch.</summary>
        public bool RandomPitch;

        /// <summary>Gravity pulls the sprites (32 a turn); false = they keep to their thrust.</summary>
        public bool Gravity;

        /// <summary>Orbit: rings of sprites (elevations), each of <see cref="Count"/> azimuths.</summary>
        public int Rings;

        /// <summary>Orbit: elevation of the first ring and step between rings (0 … 2,047; 0 = below the centre).</summary>
        public int ElevationStart, ElevationStep;

        /// <summary>Orbit or ring radius in units.</summary>
        public int Radius;

        /// <summary>Orbit or ring angle step a turn.</summary>
        public int Step;

        /// <summary>
        /// Orbit: the centre falls this much a turn from <see cref="EffectVisual.Height"/>; the sprites fly off when it lands.
        /// Ballistic puffs: each puff further back sits this much more below the last step's climb (the volcano shots' 16).
        /// </summary>
        public int Fall;

        /// <summary>
        /// Puffs of a lobbed shot: puff k (1 … count) at k half steps back along its step and k · (−climb / 2) − fall · k(k −
        /// 1) / 2 up, every turn it flies, instead of spacing along its aim.
        /// </summary>
        public bool Ballistic;

        /// <summary>
        /// Puffs dropped along the step a shot made this turn (the shaman's bolt, an effect 4 left at each): puff i at spacing
        /// · (i + 1) back, only as far back as the step, each shown once the slid head has passed it, so the line draws itself
        /// between turns; also on the turn it arrives.
        /// </summary>
        public bool Reveal;

        /// <summary>Ring: the strip each ring sprite leaves every turn, moving at <see cref="EmitSpeed"/> for <see cref="EmitTurns"/>.</summary>
        public string Emit;

        /// <summary>Ring: turns and speed of the trail sprites.</summary>
        public int EmitTurns, EmitSpeed;

        /// <summary>
        /// Ring: units the radius grows over <see cref="GrowthTurns"/> turns, each turn by the growth left / the turns left
        /// (the flatten's sparkles, so 0 → 4,778); 0 = a fixed radius. The ring's first sprite stands at <see cref="Heading"/>
        /// (the firecloud 0x200, the flatten 0), sprite k at that + k · 2,048 / count.
        /// </summary>
        public int Growth;

        /// <summary>Ring: the turns <see cref="Growth"/> is spread over.</summary>
        public int GrowthTurns;

        /// <summary>Ring: the sprites keep to the circle (no bob, the flatten's sparkles); false = the firecloud's random bob.</summary>
        public bool Steady;

        /// <summary>
        /// Ring: a trail sprite is left also on the turn the ring appears and on the turn it goes (the flatten: a small sparkle
        /// at each sparkle every one of its 15 turns, before the move and before the deletion).
        /// </summary>
        public bool TrailEnds;

        /// <summary>Ring: the trail sprites stand on the ground under the place they are left (the small sparkle).</summary>
        public bool EmitOnGround;

        /// <summary>
        /// Ring: every this-many-th sprite (0, n, 2n …) carries a light of <see cref="Strength"/> and <see cref="Flicker"/>
        /// moving with it; 0 = none.
        /// </summary>
        public int LightEvery;

        /// <summary>Light: flicker range (the boost moves by roll % flicker − flicker / 2 each turn).</summary>
        public int Flicker;

        /// <summary>The strip is <see cref="Asset"/> + "-" + the followed unit's tribe (1 … 8): one tinted strip a tribe (the shield).</summary>
        public bool TribeSprite;

        /// <summary>
        /// With <see cref="TribeSprite"/>: the tribe is the cue's param (0 … 8), not the target's owner (a ghost's flash).
        /// </summary>
        public bool TribeFromParam;

        /// <summary>The strip's clock starts at the followed unit's index, so each unit shows its own phase (the
        /// shield).</summary>
        public bool UnitPhase;

        /// <summary>
        /// The strip shows the animation clock's frame, the same for everyone (the bloodlust and hypnosis marks: sprite + clock
        /// % frames), not one from the cue's start.
        /// </summary>
        public bool ClockPhase;

        /// <summary>
        /// Rise of each frame over the body, in 1/256 of 7/8 of <see cref="BodyPixels"/>, above a base of an eighth of it (the
        /// shield's 0 → 256 → 0); null = none.
        /// </summary>
        public int[] Lift;

        /// <summary>Height in sprite pixels of the body the <see cref="Lift"/> climbs.</summary>
        public int BodyPixels;

        /// <summary>Frames this visual runs behind the unit's phase (the shield's trail layers: 1 and 2).</summary>
        public int FrameLag;

        /// <summary>Over the status's last this-many turns the sprite blinks, two turns on and two off (the shield: 15).</summary>
        public int Blink;

        /// <summary>
        /// Still sprite: drawn whole at the depth of its point pulled this many cells towards the eye, as the 1.5 paints a sprite in
        /// the depth bucket of its point (0 = per pixel). A sprite standing under the ground (the sinking sites' dust, ground − 0x70)
        /// is then not cut by the slope in front of it, while land nearer than that still hides it.
        /// </summary>
        public float DepthPull;

        /// <summary>
        /// Column: the strips of the element tints the cell under the bottom element gives on scorched land, from the levels of
        /// <see cref="TintFrom"/> (the whirlwind: 0x80 … 0xc8 variant −2, 0xc9 … 0xd4 3, from 0xd5 −1); each turn the bottom
        /// element takes its cell's tint and every element the tint of the one below. Null = the sprite (water:
        /// <see cref="WaterSprite"/>) for all.
        /// </summary>
        public string[] TintSprites;

        /// <summary>Column: element k keeps frame (clock at the cue − k) for its whole life.</summary>
        public bool StaticFrames;

        /// <summary>Column: drawn where the game turn put it, without sliding between turns (the column is re-placed once a turn).</summary>
        public bool Snap;

        /// <summary>Column: from this many turns after the cue the top element goes each turn (the whirlwind's collapse, stage 1).</summary>
        public int CollapseAfter;

        /// <summary>
        /// Strips to choose from (null = none): a sprite shows variants[the cue's param mod count] (the level reeds: 0x219 +
        /// rand % 12); a cell decor draws variants[the effect's index mod count] as its decor (the swamp's reeds).
        /// </summary>
        public string[] Variants;

        /// <summary>Cell decor: the decor shows on a cell when the draw random % <see cref="DecorOutOf"/> is below this (the swamp: 2).</summary>
        public int DecorChance;

        /// <summary>Cell decor: the draw random's range for <see cref="DecorChance"/> (the swamp: 5).</summary>
        public int DecorOutOf;

        /// <summary>Cell decor: the square's reach in cells from its centre (1 = 3 × 3).</summary>
        public int Cells;

        /// <summary>
        /// The scorch level (the cell's byte +6) from which <see cref="ScorchedSprite"/> is drawn instead (the whirlwind's dust: 0x80)
        /// and from which a cell decor's cell no longer holds it (the swamp: 0x80).
        /// </summary>
        public int ScorchedFrom;

        /// <summary>
        /// Column: the scorch level from which each of <see cref="TintSprites"/> applies, in the same order and rising (the
        /// whirlwind: 0x80, 0xc9, 0xd5); below the first the plain strip.
        /// </summary>
        public int[] TintFrom;

        /// <summary>The tribe strips' ids, index = tribe raw (0 = neutral, the plain asset); built on load.</summary>
        public string[] TribeAssets;

        /// <summary><see cref="Variants"/>[<paramref name="n"/> mod count] (negative n wraps), or null when there are none.</summary>
        public string VariantAt(long n)
        {
            if (Variants == null)
            {
                return null;
            }

            int count = Variants.Length;
            return Variants[(int)(((n % count) + count) % count)];
        }
    }
}
