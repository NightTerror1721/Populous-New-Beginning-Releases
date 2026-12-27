namespace Populous.Presentation.Cameras
{
    /// <summary>
    /// How far the camera is knocked this turn: the pivot moved by <see cref="X"/>, <see cref="Z"/> world units and the heading
    /// by <see cref="Heading"/> angle steps. Read-only view data; the state the player moves is not changed.
    /// </summary>
    public readonly struct CameraShake
    {
        /// <summary>A shake of the given offsets.</summary>
        public CameraShake(int x, int z, int heading)
        {
            X = x;
            Z = z;
            Heading = heading;
        }

        /// <summary>Pivot offset along X, world units.</summary>
        public int X { get; }

        /// <summary>Pivot offset along Z, world units.</summary>
        public int Z { get; }

        /// <summary>Heading offset, angle steps (2,048 a turn).</summary>
        public int Heading { get; }

        /// <summary>True when it moves nothing.</summary>
        public bool IsNone => X == 0 && Z == 0 && Heading == 0;

        /// <summary>Whether two shakes move the camera the same.</summary>
        public bool SameAs(in CameraShake other) => X == other.X && Z == other.Z && Heading == other.Heading;
    }
}
