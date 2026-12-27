namespace Populous.Data.Generation
{
    /// <summary>Base of the shipped algorithms: keeps the context and gives the shared helpers.</summary>
    public abstract class MapTypeAlgorithm : IMapTypeAlgorithm
    {
        /// <summary>The context of this attempt.</summary>
        protected MapGenContext Context { get; private set; }

        /// <summary>Map side in cells.</summary>
        protected int Side => Context.Side;

        /// <summary>Relief factor A, Q16.</summary>
        protected int A => Context.Relief;

        /// <summary>Mountain factor M, Q16.</summary>
        protected int M => Context.Mountains;

        /// <inheritdoc/>
        public void Prepare(MapGenContext context)
        {
            Context = context;
            Build();
        }

        /// <inheritdoc/>
        public abstract int Potential(int x, int z);

        /// <inheritdoc/>
        public abstract int Height(int x, int z, int coastDistance, int potential);

        /// <inheritdoc/>
        public virtual void CarveWater(WaterCarver water)
        {
        }

        /// <inheritdoc/>
        public virtual bool ShapesCoast => false;

        /// <inheritdoc/>
        public virtual bool HasMountains => true;

        /// <inheritdoc/>
        public virtual bool UsesLandPercent => true;

        /// <summary>Builds the noise fields (called by <see cref="Prepare"/>).</summary>
        protected abstract void Build();

        /// <summary>An fBm field of stream <paramref name="name"/>.</summary>
        protected NoiseField Fbm(string name, int frequencyTenths, int octaves) =>
            Context.Noise.Fbm(Context.Rng(name), frequencyTenths, octaves);

        /// <summary>A ridged field of stream <paramref name="name"/>.</summary>
        protected NoiseField Ridged(string name, int frequencyTenths, int octaves) =>
            Context.Noise.Ridged(Context.Rng(name), frequencyTenths, octaves);

        /// <summary>A billow field of stream <paramref name="name"/>.</summary>
        protected NoiseField Billow(string name, int frequencyTenths, int octaves) =>
            Context.Noise.Billow(Context.Rng(name), frequencyTenths, octaves);

        /// <summary>A Worley field of stream <paramref name="name"/>.</summary>
        protected WorleyField Worley(string name, int frequencyTenths) =>
            Context.Noise.Worley(Context.Rng(name), frequencyTenths);

        /// <summary>min(1, coastDistance / cells), Q16: the beach ramp.</summary>
        protected static int Ramp(int coastDistance, int cells) =>
            coastDistance >= cells ? Fx.One : (coastDistance << 16) / cells;

        /// <summary><paramref name="fraction"/> of the side, Q16 cells (fraction in thousandths: 110 = 0.11).</summary>
        protected int SideFraction(int thousandths) => (int)(((long)Side << 16) * thousandths / 1000);

        /// <summary>A Q16 height to game units.</summary>
        protected static int Units(long q16) => (int)(q16 >> 16);

        /// <summary>v × A, Q16.</summary>
        protected int TimesA(int v) => Fx.Mul(v, A);

        /// <summary>v × M, Q16.</summary>
        protected int TimesM(int v) => Fx.Mul(v, M);

        /// <summary>Wrapped distance from cell (x, z) to the Q16 point (px, pz), Q16.</summary>
        protected int DistanceTo(int x, int z, int px, int pz) => TorusMath.Distance(x << 16, z << 16, px, pz, Side);
    }
}
