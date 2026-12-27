using System;

namespace Populous.Simulation.Fire
{
    /// <summary>
    /// The cues of fires and burning buildings (<see cref="Ignition"/>), by name (recipes in <c>Resources/Fx/effects.json</c>,
    /// sound ids of the original) and their indices in the match's cue table.
    /// </summary>
    public sealed class FireCues
    {
        /// <summary>Each turn of a burning fire scenery, on it: sound 6 (files 364–367).</summary>
        public const string CrackleCue = "fire-crackle";

        /// <summary>Each turn of a burning building while its counter is above <c>fireWoodAt</c> (126 … 80): sound 0x53 (files
        /// 368–371).</summary>
        public const string RoarCue = "building-fire-roar";

        /// <summary>The light of a burning building's first fire, on that fire while it lives.</summary>
        public const string LightCue = "building-fire-light";

        /// <summary>The names, in the order the indices are interned.</summary>
        public static readonly string[] Names = { CrackleCue, RoarCue, LightCue };

        /// <summary>Indices from <paramref name="intern"/> (the match's cue table).</summary>
        public FireCues(Func<string, int> intern)
        {
            if (intern == null)
            {
                throw new ArgumentNullException(nameof(intern));
            }

            Crackle = intern(CrackleCue);
            Roar = intern(RoarCue);
            Light = intern(LightCue);
        }

        /// <summary>Index of <see cref="CrackleCue"/>.</summary>
        public int Crackle { get; }

        /// <summary>Index of <see cref="RoarCue"/>.</summary>
        public int Roar { get; }

        /// <summary>Index of <see cref="LightCue"/>.</summary>
        public int Light { get; }
    }
}
