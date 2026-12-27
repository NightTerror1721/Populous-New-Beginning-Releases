using System;

namespace Populous.Simulation.Behaviours.Activities
{
    /// <summary>
    /// The cues of a drowning person (<see cref="DrowningActivity"/>), by name (recipes in <c>Resources/Fx/effects.json</c>,
    /// sound ids of the original) and their indices in the match's cue table.
    /// </summary>
    public sealed class DrowningCues
    {
        /// <summary>It falls in: its cry, sound 0x11 (V_drwn01 … 03).</summary>
        public const string CryCue = "drown-cry";

        /// <summary>It falls in: the water splash (effect 0x41, its own sound 0x2c).</summary>
        public const string SplashCue = "splash";

        /// <summary>It goes under (state 3, dying): sound 0x10 (v_die).</summary>
        public const string DeathCue = "drown-death";

        /// <summary>A shaman goes under: sound 0xf.</summary>
        public const string ShamanDeathCue = "drown-death-shaman";

        /// <summary>The names, in the order the indices are interned.</summary>
        public static readonly string[] Names = { CryCue, SplashCue, DeathCue, ShamanDeathCue };

        /// <summary>Indices from <paramref name="intern"/> (the match's cue table).</summary>
        public DrowningCues(Func<string, int> intern)
        {
            if (intern == null)
            {
                throw new ArgumentNullException(nameof(intern));
            }

            Cry = intern(CryCue);
            Splash = intern(SplashCue);
            Death = intern(DeathCue);
            ShamanDeath = intern(ShamanDeathCue);
        }

        /// <summary>Index of <see cref="CryCue"/>.</summary>
        public int Cry { get; }

        /// <summary>Index of <see cref="SplashCue"/>.</summary>
        public int Splash { get; }

        /// <summary>Index of <see cref="DeathCue"/>.</summary>
        public int Death { get; }

        /// <summary>Index of <see cref="ShamanDeathCue"/>.</summary>
        public int ShamanDeath { get; }
    }
}
