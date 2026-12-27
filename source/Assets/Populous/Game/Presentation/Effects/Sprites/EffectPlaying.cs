using Populous.Core.Spatial;
using EntityId = Populous.Core.Identity.EntityId;

namespace Populous.Presentation.Effects.Sprites
{
    /// <summary>One sprite playing: its strip on a pooled quad, where and how long it shows, and how it moves.</summary>
    internal struct EffectPlaying
    {
        /// <summary>The strip shown.</summary>
        public EffectStrip Strip;

        /// <summary>The quad it is drawn on.</summary>
        public EffectQuad Quad;

        /// <summary>The turn it started.</summary>
        public long StartTurn;

        /// <summary>The animation frame.</summary>
        public long Frame;

        /// <summary>Height of the source (an effect that flies, the plague's cloud, a lifted unit) above the ground under it.</summary>
        public int Lift;

        /// <summary>Turns it shows (0: the strip's frames, or while it follows something).</summary>
        public int Turns;

        /// <summary>Where it stands.</summary>
        public WorldCoord At;

        /// <summary>Height above the ground.</summary>
        public int Height;

        /// <summary>Size percent.</summary>
        public int Scale;

        /// <summary>Follows <see cref="Target"/> while it lives.</summary>
        public bool Follow;

        /// <summary>The unit or effect it comes from.</summary>
        public EntityId Target;

        /// <summary>The status it shows (−1: none).</summary>
        public int Status;

        /// <summary>The next stage.</summary>
        public EffectStrip Then;

        /// <summary>Turns of the next stage.</summary>
        public int ThenTurns;

        /// <summary>Grows from 1/16 and fades over its last turns.</summary>
        public bool Grow;

        /// <summary>One frame a game turn instead of the animation clock.</summary>
        public bool PerTurn;

        /// <summary>How it moves.</summary>
        public EffectSpriteMotion Motion;

        /// <summary>A moving sprite's body (absolute altitude).</summary>
        public EffectBody Body;

        /// <summary>A moving sprite's turns left.</summary>
        public int Life;

        /// <summary>Orbit and ring: the centre's index.</summary>
        public int Centre;

        /// <summary>Orbit and ring: angles, radius and step a turn.</summary>
        public int Azimuth, Elevation, Radius, Step;

        /// <summary>Orbit: flying off since the centre landed.</summary>
        public bool Falling;

        /// <summary>Ring: the trail strip left each turn, its turns and speed, and its next stage.</summary>
        public EffectStrip Trail;

        /// <summary>Ring: turns of each trail sprite.</summary>
        public int TrailTurns;

        /// <summary>Ring: speed of each trail sprite.</summary>
        public int TrailSpeed;

        /// <summary>Ring: the trail's next stage.</summary>
        public EffectStrip TrailThen;

        /// <summary>Ring: turns of the trail's next stage.</summary>
        public int TrailThenTurns;

        /// <summary>Ring: pitch step a turn, size, and the bob (0 → 1 → 2 → 1 → 0) and its direction.</summary>
        public int PitchStep, RingSize, Bob, BobState;

        /// <summary>Ring: radius growth left and the turns it is spread over (each turn growth / turns).</summary>
        public int Growth, GrowthTurns;

        /// <summary>Ring: no bob.</summary>
        public bool Steady;

        /// <summary>Ring: the trail is left also on the first and the last turn.</summary>
        public bool TrailEnds;

        /// <summary>Ring: the trail sprites stand on the ground.</summary>
        public bool TrailOnGround;

        /// <summary>A light moving with the sprite: strength (0 = none) and flicker.</summary>
        public int LightStrength, LightFlicker;

        /// <summary>A moving sprite: true once it has a place a turn ago (drawn slid to the current one).</summary>
        public bool HasPrevious;

        /// <summary>A moving sprite's place a turn ago.</summary>
        public int PreviousX, PreviousY, PreviousZ;

        /// <summary>Lifted status sprites (the shield): the rise curve.</summary>
        public int[] LiftCurve;

        /// <summary>The height in pixels of the body the curve climbs.</summary>
        public int BodyPixels;

        /// <summary>Blinks over the status's last this-many turns.</summary>
        public int Blink;

        /// <summary>How far, in cells, the whole quad's depth is pulled towards the eye (0 = per pixel, as <see cref="EffectVisual.DepthPull"/>).</summary>
        public float DepthPull;

        /// <summary>A shot's revealed puff: hidden in the shot turn <see cref="RevealTick"/> until the shots' slide reaches this (0 = shown at once).</summary>
        public float RevealAt;

        /// <summary>The first tick of the shot turn the puff was dropped in.</summary>
        public long RevealTick;
    }
}
