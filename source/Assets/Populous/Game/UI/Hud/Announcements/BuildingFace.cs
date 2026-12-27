namespace Populous.UI.Hud.Announcements
{
    /// <summary>A face's state in the building sequence.</summary>
    public struct BuildingFace
    {
        /// <summary>Flung-out distance (model units); once marked to go, the highest depth key seen.</summary>
        public int Offset;

        /// <summary>Tumble angles about its centre.</summary>
        public int A1, A2, A3;

        /// <summary>Own spin (its turn while flung out; the model's spin when it leaves).</summary>
        public int Spin;

        /// <summary>Spin speed while flung out (rand % 34); once gone, steps left of its flight (10 … 0).</summary>
        public int Counter;

        /// <summary>1 = flying to the button, 2 = waiting to go, 4 = goes next step.</summary>
        public byte Flags;
    }
}
