namespace Populous.Simulation.Projectiles
{
    /// <summary>
    /// Values a shot hands to the effect it spawns where it lands (the effect's first params, in order), for shots whose
    /// numbers depend on the shooter (the firewarrior's blast: splash, direct and building damage, plan F11.7).
    /// </summary>
    public readonly struct ShotArgs
    {
        /// <summary>The most values a shot carries.</summary>
        public const int Max = 4;

        /// <summary>One value (the first param; the effect's defaults fill the rest).</summary>
        public ShotArgs(int a)
        {
            A = a;
            B = 0;
            C = 0;
            D = 0;
            Given = 1;
        }

        /// <summary>Three values, all given.</summary>
        public ShotArgs(int a, int b, int c)
        {
            A = a;
            B = b;
            C = c;
            D = 0;
            Given = 7;
        }

        // Every field as a save wrote it (plan F17.3).
        private ShotArgs(int a, int b, int c, int d, uint given)
        {
            A = a;
            B = b;
            C = c;
            D = d;
            Given = given;
        }

        /// <summary>Arguments exactly as a save wrote them (plan F17.3).</summary>
        internal static ShotArgs FromSaved(int a, int b, int c, int d, uint given) => new ShotArgs(a, b, c, d, given);

        /// <summary>First value.</summary>
        public int A { get; }

        /// <summary>Second value.</summary>
        public int B { get; }

        /// <summary>Third value.</summary>
        public int C { get; }

        /// <summary>Fourth value.</summary>
        public int D { get; }

        /// <summary>Which values are given (bit i = value i); the effect's defaults fill the rest.</summary>
        public uint Given { get; }

        /// <summary>Value <paramref name="index"/> (0 … 3).</summary>
        public int this[int index] => index == 0 ? A : index == 1 ? B : index == 2 ? C : D;
    }
}
