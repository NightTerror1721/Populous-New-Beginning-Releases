using System;

namespace Populous.Simulation.Hunters
{
    /// <summary>
    /// The cues a flying hunter plays (anchored on the hunter: the event's entity is the unit, its height counted from the
    /// hunter's altitude, so the view's lift of the unit plus it gives the cue's own altitude), by name (recipes in
    /// <c>Resources/Fx/effects.json</c>, sound ids of the original) and their indices in the match's cue table.
    /// </summary>
    public sealed class HunterCues
    {
        /// <summary>It is made (in the original: sound 0xd8): a spell's, a statue's or a copy.</summary>
        public const string CreatedCue = "angel-created";

        /// <summary>Every turn: its wings (in the original: sound 0xdb while the anim frame is 0, i.e. always).</summary>
        public const string WingsCue = "angel-wings";

        /// <summary>
        /// Each turn of a breath, at the hand point moved 0x80 ahead (sound 0xdc and a fire puff, explosion-2 strip); the event's
        /// param is the body's heading (the puff flies along it).
        /// </summary>
        public const string BreathCue = "angel-breath";

        /// <summary>It appears (sub-state 1 entry: sound 0xb2; the model grows from turn 2 to 26).</summary>
        public const string AppearCue = "angel-appear";

        /// <summary>Twice a turn while it appears: a sphere-smoke puff (model 3) at the point the event carries, 40 below the land.</summary>
        public const string RiseSmokeCue = "angel-rise-smoke";

        /// <summary>A victim thrown: the explosion at the hand (effect 39 explosion-2: 12 turns, sound 0xb2, a light).</summary>
        public const string ReleaseCue = "angel-release";

        /// <summary>It starts to fade (sub-state 7: the model shrinks over 16 turns).</summary>
        public const string FadeCue = "angel-fade";

        /// <summary>It goes after fading (sub-state 8: sound 0xb2 and SPHERE_EXPLODE_1 9: 64 smoke, speed 0x28, life 6).</summary>
        public const string LeaveCue = "angel-leave";

        /// <summary>It goes after exploding (sub-state 8: sound 0xb2 only).</summary>
        public const string GoneCue = "angel-gone";

        /// <summary>It explodes (every face flies, and a SIMPLE_BLAST 1 that hurts nobody [P]).</summary>
        public const string KilledCue = "angel-killed";

        /// <summary>The names, in the order the indices are interned.</summary>
        public static readonly string[] Names = { CreatedCue, WingsCue, BreathCue, AppearCue, RiseSmokeCue, ReleaseCue, FadeCue, LeaveCue, GoneCue, KilledCue };

        /// <summary>Indices from <paramref name="intern"/> (the match's cue table).</summary>
        public HunterCues(Func<string, int> intern)
        {
            if (intern == null)
            {
                throw new ArgumentNullException(nameof(intern));
            }

            Created = intern(CreatedCue);
            Wings = intern(WingsCue);
            Breath = intern(BreathCue);
            Appear = intern(AppearCue);
            RiseSmoke = intern(RiseSmokeCue);
            Release = intern(ReleaseCue);
            Fade = intern(FadeCue);
            Leave = intern(LeaveCue);
            Gone = intern(GoneCue);
            Killed = intern(KilledCue);
        }

        /// <summary>Index of <see cref="CreatedCue"/>.</summary>
        public int Created { get; }

        /// <summary>Index of <see cref="WingsCue"/>.</summary>
        public int Wings { get; }

        /// <summary>Index of <see cref="BreathCue"/>.</summary>
        public int Breath { get; }

        /// <summary>Index of <see cref="AppearCue"/>.</summary>
        public int Appear { get; }

        /// <summary>Index of <see cref="RiseSmokeCue"/>.</summary>
        public int RiseSmoke { get; }

        /// <summary>Index of <see cref="ReleaseCue"/>.</summary>
        public int Release { get; }

        /// <summary>Index of <see cref="FadeCue"/>.</summary>
        public int Fade { get; }

        /// <summary>Index of <see cref="LeaveCue"/>.</summary>
        public int Leave { get; }

        /// <summary>Index of <see cref="GoneCue"/>.</summary>
        public int Gone { get; }

        /// <summary>Index of <see cref="KilledCue"/>.</summary>
        public int Killed { get; }
    }
}
