using System;
using System.Collections.Generic;

namespace Populous.Data.Appearance
{
    /// <summary>
    /// Which clip a person's pose shows (plan F8, D21, F8.7): <c>people.json</c> <c>poseClips</c>. The clip, the clip while
    /// carrying wood, a fallback for looks without the clip (then <c>stand</c>), and an optional hold: after each loop the
    /// first frame stays for <see cref="HoldTurns"/> + rand <see cref="HoldRandomTurns"/> turns (the original's pray).
    /// </summary>
    public sealed class PoseClipDefinition : IEquatable<PoseClipDefinition>
    {
        /// <summary>Pose names, in the simulation's pose order (standing 0 … kneeling 7).</summary>
        public static readonly string[] PoseNames =
        {
            "standing", "walking", "idle-action", "working", "praying", "eating", "drinking", "kneeling", "sitting", "dying", "casting",
            "flying", "rolling", "fleeing", "levelling", "pray-resting", "strike-light", "strike-heavy", "strike-special", "blocking",
            "shooting", "opening-book", "preaching", "preach-gesture-one", "preach-gesture-two",
            "setting-fire", "dancing", "dance-hop", "pushed", "fidget-a", "fidget-b", "fidget-c",
            "levitating", "riding", "riding-still", "vehicle-hop", "lost",
        };

        /// <summary>A row of the table.</summary>
        /// <exception cref="ArgumentException">An unknown pose, an empty clip or a negative hold.</exception>
        public PoseClipDefinition(string pose, string clip, string carrying = null, string fallback = null, int holdTurns = 0,
            int holdRandomTurns = 0, bool once = false, bool still = false)
        {
            Once = once;
            Still = still;
            if (holdTurns < 0 || holdRandomTurns < 0)
            {
                throw new ArgumentException("pose \"" + pose + "\": the hold must be 0 or more");
            }

            HoldTurns = holdTurns;
            HoldRandomTurns = holdRandomTurns;
            if (Array.IndexOf(PoseNames, pose) < 0)
            {
                throw new ArgumentException("unknown pose \"" + pose + "\"");
            }

            if (string.IsNullOrEmpty(clip))
            {
                throw new ArgumentException("pose \"" + pose + "\" needs a clip");
            }

            Pose = pose;
            Clip = clip;
            Carrying = string.IsNullOrEmpty(carrying) ? null : carrying;
            Fallback = string.IsNullOrEmpty(fallback) ? null : fallback;
        }

        /// <summary>The table used when <c>people.json</c> has none.</summary>
        public static IReadOnlyList<PoseClipDefinition> Defaults { get; } = new[]
        {
            new PoseClipDefinition("standing", "stand", carrying: "stand-wood"),
            new PoseClipDefinition("walking", "walk", carrying: "walk-wood"),
            new PoseClipDefinition("idle-action", "scratch", fallback: "press-up"),
            new PoseClipDefinition("working", "work"),
            // After each loop the pray anim freezes on its first frame for 4 + rand 8 turns, plus the turn the loop wrapped on:
            // 5 … 12 turns with the arms down.
            new PoseClipDefinition("praying", "pray", holdTurns: 5, holdRandomTurns: 8),
            new PoseClipDefinition("eating", "eat"),
            new PoseClipDefinition("drinking", "drink"),
            new PoseClipDefinition("kneeling", "kneel", fallback: "drink"),
            // The drum tower's guard plays the sit anim once and holds its last frame.
            new PoseClipDefinition("sitting", "sit", fallback: "stand", once: true),
            // The trance plays the shaman's FSHAMEN_CAST anim (entry 109); others fall back to praying.
            new PoseClipDefinition("casting", "cast", fallback: "pray"),
            // Running in a panic (variant 25, *_FLEE; the wild and the shaman have their run: walk).
            new PoseClipDefinition("flying", "fly", fallback: "walk"),
            new PoseClipDefinition("rolling", "roll", fallback: "fly"),
            new PoseClipDefinition("fleeing", "flee", fallback: "walk"),
            // The levelling hop (variant row 7, the jump); with wood, the stand-with-wood row.
            new PoseClipDefinition("levelling", "jump", carrying: "stand-wood", fallback: "work"),
            new PoseClipDefinition("pray-resting", "pray", still: true),
            // Fights: the three strike moves and the block / stagger, each played once (the clip names are our reading of the
            // S_ANIM_* rows: move 2 pushes, 3 punches, 4 kicks; the block flinches).
            new PoseClipDefinition("strike-light", "push", fallback: "punch", once: true),
            new PoseClipDefinition("strike-heavy", "punch", once: true),
            new PoseClipDefinition("strike-special", "kick", fallback: "punch", once: true),
            new PoseClipDefinition("blocking", "flinch", fallback: "stand", once: true),
            // The firewarrior's fire row 15: its sheet's fist-attack clip.
            new PoseClipDefinition("shooting", "fist-attack", fallback: "punch", once: true),
        };

        /// <summary>The pose's name.</summary>
        public string Pose { get; }

        /// <summary>Its clip.</summary>
        public string Clip { get; }

        /// <summary>Its clip while carrying wood, or null.</summary>
        public string Carrying { get; }

        /// <summary>Tried when the look has no <see cref="Clip"/>, or null.</summary>
        public string Fallback { get; }

        /// <summary>Turns the first frame is held after each loop (0 = no hold, the clip loops).</summary>
        public int HoldTurns { get; }

        /// <summary>Random extra turns of each hold.</summary>
        public int HoldRandomTurns { get; }

        /// <summary>The pose's number (index in <see cref="PoseNames"/>).</summary>
        public int PoseIndex => Array.IndexOf(PoseNames, Pose);

        /// <summary>Plays the clip once and holds its last frame (a looping clip loops otherwise).</summary>
        public bool Once { get; }

        /// <summary>Shows the clip's first frame only (the 1.5's anim stopped on frame 0).</summary>
        public bool Still { get; }

        /// <inheritdoc />
        public bool Equals(PoseClipDefinition other) =>
            other != null && Pose == other.Pose && Clip == other.Clip && Carrying == other.Carrying && Fallback == other.Fallback
            && HoldTurns == other.HoldTurns && HoldRandomTurns == other.HoldRandomTurns && Once == other.Once && Still == other.Still;

        /// <inheritdoc />
        public override bool Equals(object obj) => Equals(obj as PoseClipDefinition);

        /// <inheritdoc />
        public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Pose);
    }
}
