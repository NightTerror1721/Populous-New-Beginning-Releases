using System;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// How a unit dies (plan F10.5, D16): how many turns it lies dying, the clip it shows meanwhile (a clip name of the unit's
    /// look, or of the shared death looks) and a cue. Killing pieces name a death; the event <c>unit.died</c> carries it.
    /// </summary>
    public sealed class DeathDefinition : IEquatable<DeathDefinition>
    {
        /// <summary>A death.</summary>
        /// <exception cref="ArgumentException">Invalid id or a negative duration.</exception>
        public DeathDefinition(string id, int turns, string pose = null, string cue = null, bool leavesBody = false, string then = null,
            bool thrown = false, string afloat = null, bool soul = false, bool hold = false, int rise = 0, int fade = 0,
            string fallback = null, int fallbackSpin = 0, bool hidden = false, string waterEffect = null, int dropWood = 0, bool reborn = false,
            int poseDelay = 0, bool ground = false, int framesPerSecond = 0)
        {
            Id = DefinitionId.Require(id, "death");
            Turns = DefinitionId.NotNegative(turns, id, "turns");
            Pose = pose;
            Cue = cue == null ? null : DefinitionId.Require(cue, "death \"" + id + "\" cue");
            LeavesBody = leavesBody;
            Then = then == null ? null : DefinitionId.Require(then, "death \"" + id + "\" then");
            Thrown = thrown;
            Afloat = afloat == null ? null : DefinitionId.Require(afloat, "death \"" + id + "\" afloat");
            Soul = soul;
            Hold = hold;
            Rise = DefinitionId.NotNegative(rise, id, "rise");
            Fade = fade < 0 || fade > 255 ? throw new ArgumentException("death \"" + id + "\": fade must be 0 … 255", nameof(fade)) : fade;
            Fallback = fallback;
            FallbackSpin = fallbackSpin;
            Hidden = hidden;
            WaterEffect = waterEffect == null ? null : DefinitionId.Require(waterEffect, "death \"" + id + "\" waterEffect");
            DropWood = DefinitionId.NotNegative(dropWood, id, "dropWood");
            Reborn = reborn;
            PoseDelay = DefinitionId.NotNegative(poseDelay, id, "poseDelay");
            Ground = ground;
            FramesPerSecond = DefinitionId.NotNegative(framesPerSecond, id, "framesPerSecond");
        }

        /// <summary>Stable id ("electrocuted", "drowned"…).</summary>
        public string Id { get; }

        /// <summary>Turns between the death and the unit's removal.</summary>
        public int Turns { get; }

        /// <summary>Clip shown while dying, or null (the unit's default dying clip).</summary>
        public string Pose { get; }

        /// <summary>Cue at the death, or null.</summary>
        public string Cue { get; }

        /// <summary>Reserved for corpses that stay (not used by the original's deaths).</summary>
        public bool LeavesBody { get; }

        /// <summary>
        /// The death that follows once <see cref="Turns"/> are over (its pose and turns, no new death event), or null: the unit
        /// is released. The original's electrocuted person (state 44) dies the ordinary way 18 turns later.
        /// </summary>
        public string Then { get; }

        public bool Thrown { get; }

        /// <summary>
        /// The death begun instead when this one starts on a body lying in the water or on a wild person, or null. The
        /// original's soul skips the fall, the body and the rise and goes straight up when the person was wild or stood at or
        /// under a point that is not land.
        /// </summary>
        public string Afloat { get; }

        /// <summary>
        /// The person is gone and only its soul is shown (internal 12, plays on): it no longer counts in its tribe's people.
        /// </summary>
        public bool Soul { get; }

        /// <summary>The clip stays on its last frame.</summary>
        public bool Hold { get; }

        /// <summary>World units the body goes up each turn, 0 = it stays.</summary>
        public int Rise { get; }

        /// <summary>
        /// How see-through the body is, 0 (solid) … 255 (gone): the soul's ghost flag is drawn by the 1.5 at alpha 0x55, so a
        /// fade of 170.
        /// </summary>
        public int Fade { get; }

        /// <summary>The clip shown when the unit's look has no <see cref="Pose"/> clip, or null (the wild's soul: WILD_FLY 108).</summary>
        public string Fallback { get; }

        /// <summary>Heading steps (of 2,048) the body turns each turn while it shows <see cref="Fallback"/> (the wild soul: 0x5b).</summary>
        public int FallbackSpin { get; }

        /// <summary>Not drawn.</summary>
        public bool Hidden { get; }

        /// <summary>
        /// Effect started at the body each turn of this death while it is not over land, or null.
        /// </summary>
        public string WaterEffect { get; }

        /// <summary>
        /// Height above the ground (world units, with <see cref="Rise"/>) at which the wood the unit carried falls as piles,
        /// one a wood unit, 0 = never (piles 5/0xb with sound 0xb).
        /// </summary>
        public int DropWood { get; }

        /// <summary>
        /// At its end a wild person's soul is born again as a wild person of its type at a random land point, while the world's
        /// people are under their limit.
        /// </summary>
        public bool Reborn { get; }

        public int PoseDelay { get; }

        /// <summary>The body is put on the ground every turn (the soul's corpse, the sea's 0).</summary>
        public bool Ground { get; }

        /// <summary>
        /// Clip frames a second of game time, 0 = the clip's own pace (a frame a turn).
        /// </summary>
        public int FramesPerSecond { get; }

        /// <inheritdoc />
        public bool Equals(DeathDefinition other) =>
            other != null && Id == other.Id && Turns == other.Turns && Pose == other.Pose && Cue == other.Cue && LeavesBody == other.LeavesBody
            && Then == other.Then && Thrown == other.Thrown && Afloat == other.Afloat && Soul == other.Soul && Hold == other.Hold
            && Rise == other.Rise && Fade == other.Fade && Fallback == other.Fallback && FallbackSpin == other.FallbackSpin
            && Hidden == other.Hidden && WaterEffect == other.WaterEffect && DropWood == other.DropWood && Reborn == other.Reborn
            && PoseDelay == other.PoseDelay && Ground == other.Ground && FramesPerSecond == other.FramesPerSecond;

        /// <inheritdoc />
        public override bool Equals(object obj) => Equals(obj as DeathDefinition);

        /// <inheritdoc />
        public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Id);

        /// <inheritdoc />
        public override string ToString() => "death " + Id;
    }
}
