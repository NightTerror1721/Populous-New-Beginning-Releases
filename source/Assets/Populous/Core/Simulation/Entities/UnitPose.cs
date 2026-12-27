namespace Populous.Simulation.Entities
{
    /// <summary>
    /// What a unit's body is doing, as far as its animation is concerned (plan F5, D8). The behaviour state machine is
    /// F8's; behaviours keep setting the pose (<see cref="Flying"/>, <see cref="Rolling"/> and <see cref="Fleeing"/> are drawn
    /// from the mover's and the activity's state instead). The view maps (pose, carrying wood) to a clip (<c>people.json</c>
    /// <c>poseClips</c>, plan F8.7).
    /// </summary>
    public enum UnitPose : byte
    {
        /// <summary>Standing still.</summary>
        Standing = 0,

        /// <summary>Walking (F5.10: straight to <see cref="UnitData.Destination"/>).</summary>
        Walking = 1,

        /// <summary>An idle action while waiting at the goal (brave scratching, warriors doing press-ups).</summary>
        IdleAction = 2,

        /// <summary>Working: chopping wood (plan F8, D21; F8.5).</summary>
        Working = 3,

        /// <summary>Praying toward the shaman (worshippers, F8.4).</summary>
        Praying = 4,

        /// <summary>A wild person eating (F8.4).</summary>
        Eating = 5,

        /// <summary>A wild person drinking (F8.4).</summary>
        Drinking = 6,

        /// <summary>A wild person kneeling between sips.</summary>
        Kneeling = 7,

        /// <summary>Sitting inside a building where it stays visible (the drum tower's guard, plan F9.18).</summary>
        Sitting = 8,

        /// <summary>Dying (plan F10.5): the death's clip plays for its turns, then the unit is released.</summary>
        Dying = 9,

        /// <summary>The shaman in her spell trance.</summary>
        Casting = 10,

        /// <summary>
        /// In the air knocked off its feet, or carried by a whirlwind (or state 24 IN_WHIRLWIND → person anim variant 12,
        /// WILD_FLY 108). Drawn from the mover's state (<c>PersonPoses</c>), not set by the behaviours.
        /// </summary>
        Flying = 11,

        /// <summary>
        /// On the ground knocked off its feet, until it gets control back (WILD_ROLL 130). Drawn from the mover's state.
        /// </summary>
        Rolling = 12,

        /// <summary>
        /// Running in a panic: fleeing, on fire, in the angel's hand (in the original: states 26 RUN_AWAY, 31 ON_FIRE; the wild
        /// and the shaman run, WILD_RUN 1, SHAMEN_RUN 26). Drawn from the activity.
        /// </summary>
        Fleeing = 13,

        /// <summary>
        /// With wood it hops in the stand-with-wood row.
        /// </summary>
        Levelling = 14,

        /// <summary>
        /// Kneeling at a worship site between prayers, arms down: the pray clip stopped on its first frame (for 8 + rand 16
        /// turns).
        /// </summary>
        PrayResting = 15,

        /// <summary>A fight's light strike (move 2, plan F11.3).</summary>
        StrikeLight = 16,

        /// <summary>A fight's heavy strike (move 3).</summary>
        StrikeHeavy = 17,

        /// <summary>A fight's special strike (move 4, one-sided).</summary>
        StrikeSpecial = 18,

        /// <summary>Blocking or reeling from a blow in a fight.</summary>
        Blocking = 19,

        /// <summary>A ranged unit throwing its shots (the firewarrior's fire row 15, clip <c>fist-attack</c>; plan F11.7).</summary>
        Shooting = 20,

        /// <summary>A preacher opening its book (anim 0x5f <c>RELIGIOUS_BOOK_OUT</c>, clip <c>book-out</c>; plan F11.9).</summary>
        OpeningBook = 21,

        /// <summary>A preacher preaching (anim 0x61 <c>RELIGIOUS_PREACH</c>, clip <c>preach</c>).</summary>
        Preaching = 22,

        /// <summary>A preacher's first gesture (anim 0x62, clip <c>preach-one</c>).</summary>
        PreachGestureOne = 23,

        /// <summary>A preacher's second gesture (anim 0x63, clip <c>preach-two</c>).</summary>
        PreachGestureTwo = 24,

        /// <summary>A spy setting fire to a tree, a pile or a building (anim 0x65 <c>SPY_SET_FIRE</c>, clip <c>set-fire</c>; plan F11.10).</summary>
        SettingFire = 25,

        /// <summary>
        /// Hopping in the victory dance (*_JUMP 38–42, looped; the shaman stands).
        /// </summary>
        Dancing = 26,

        /// <summary>A conga line's hop, held.</summary>
        DanceHop = 27,

        /// <summary>Thrown by the pre-fight shove (in the original: variant 11; the shaman stands).</summary>
        Pushed = 28,

        /// <summary>Idle fidget, first row (*_CHEER_A).</summary>
        FidgetA = 29,

        /// <summary>Idle fidget, second row (variant 22, *_CHEER_B).</summary>
        FidgetB = 30,

        /// <summary>Idle fidget, third row (variant 23, *_CHEER_C).</summary>
        FidgetC = 31,

        /// <summary>The shaman levitating before she moves her site (in the original: anim 0x5d
        /// <c>SHAMEN_LEVITATE</c>).</summary>
        Levitating = 32,

        /// <summary>
        /// Aboard a moving vehicle (in the original: in a vehicle, the *_PADDLE anims 146 … 150). Drawn only: the presentation
        /// derives it from the rider's state.
        /// </summary>
        Riding = 33,

        /// <summary>Aboard a vehicle that stands (no animation, until the driver's speed is not 0).</summary>
        RidingStill = 34,

        /// <summary>
        /// Hopping on or off a vehicle (*_JUMP 38 … 42; the shaman stands). Drawn only.
        /// </summary>
        VehicleHop = 35,

        /// <summary>
        /// Standing unable to reach where it was sent (<see cref="Movement.MoveStatus.Unreachable"/>, the original state 33):
        /// arms up (the cheer clip that waves); the shaman stands still on her one STUCK frame (1.5
        /// <c>S_ANIM_SHAMAN_STUCK</c>).
        /// </summary>
        Lost = 36,
    }
}
