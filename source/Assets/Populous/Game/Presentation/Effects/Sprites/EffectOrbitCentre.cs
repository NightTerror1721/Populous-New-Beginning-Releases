namespace Populous.Presentation.Effects.Sprites
{
    /// <summary>The centre of an orbit or a ring: where it is, how fast it falls, whether it landed (or its turns ran out).</summary>
    internal struct EffectOrbitCentre
    {
        /// <summary>Place in units (x, z) and height units (y).</summary>
        public int X, Z, Y;

        /// <summary>Height units it falls a turn.</summary>
        public int Fall;

        /// <summary>How far below the land + 2 it goes before it lands.</summary>
        public int Sink;

        /// <summary>Turns it lasts (0: until it lands).</summary>
        public int Turns;

        /// <summary>The turn it started.</summary>
        public long StartTurn;

        /// <summary>True once it landed or its turns ran out.</summary>
        public bool Landed;
    }
}
