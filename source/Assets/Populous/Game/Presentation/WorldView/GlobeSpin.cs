using UnityEngine;

namespace Populous.Presentation.WorldView
{
    /// <summary>
    /// The World View's turn: the globe centre on the torus map. A left drag grabs the surface (the point under the cursor at
    /// the centre follows it); on release the globe keeps the drag's speed, slowed by <see cref="Friction"/> (0 = the original:
    /// no slowdown). Keys turn it at a set speed. Pure, for tests.
    /// </summary>
    public sealed class GlobeSpin
    {
        /// <summary>Fastest spin, cells a second (the original clamps a frame's move to ±0x800 units = 4 cells).</summary>
        public const float MaxCellsPerSecond = 60f;

        /// <summary>Below this the spin stops, cells a second.</summary>
        public const float RestCellsPerSecond = 0.05f;

        // Weight of the newest frame in the drag speed (an average over the last few frames, so the release keeps a steady speed).
        private const float SpeedSmoothing = 0.5f;

        private Vector2 _grabCentre;
        private Vector2 _grabScreen;
        private bool _grabbed;

        /// <summary>A spin of a map of <paramref name="side"/> cells, centred on <paramref name="centre"/>.</summary>
        public GlobeSpin(float side, Vector2 centre)
        {
            Side = side;
            Centre = GlobeProjection.Wrap(centre, side);
        }

        /// <summary>The map side, cells.</summary>
        public float Side { get; }

        /// <summary>The cell at the front of the globe, wrapped into [0, side).</summary>
        public Vector2 Centre { get; private set; }

        /// <summary>The spin, cells a second.</summary>
        public Vector2 Velocity { get; private set; }

        /// <summary>The spin's slowdown, a share of the speed lost per second (exponential); 0 keeps spinning.</summary>
        public float Friction { get; set; }

        /// <summary>True while the surface is held.</summary>
        public bool Grabbed => _grabbed;

        /// <summary>Cells moved since the start (unwrapped): the stars' parallax follows it.</summary>
        public Vector2 Travelled { get; private set; }

        /// <summary>Puts the centre at <paramref name="centre"/> and stops.</summary>
        public void Reset(Vector2 centre)
        {
            Centre = GlobeProjection.Wrap(centre, Side);
            Velocity = Vector2.zero;
            _grabbed = false;
        }

        /// <summary>Holds the surface at <paramref name="screen"/> (pixels): the spin stops.</summary>
        public void Grab(Vector2 screen)
        {
            _grabbed = true;
            _grabCentre = Centre;
            _grabScreen = screen;
            Velocity = Vector2.zero;
        }

        /// <summary>
        /// The held surface follows the cursor at <paramref name="screen"/>; <paramref name="pixelsPerCell"/> is the globe's scale at
        /// the centre. Moving right turns the map's east part away: the centre goes west.
        /// </summary>
        public void Drag(Vector2 screen, float pixelsPerCell, float deltaSeconds)
        {
            if (!_grabbed || pixelsPerCell <= 0f)
            {
                return;
            }

            Vector2 wanted = _grabCentre - ((screen - _grabScreen) / pixelsPerCell);
            Vector2 move = GlobeProjection.WrapDelta(Centre, wanted, Side);
            if (deltaSeconds > 0f)
            {
                Vector2 speed = Vector2.ClampMagnitude(move / deltaSeconds, MaxCellsPerSecond);
                Velocity = Vector2.Lerp(Velocity, speed, SpeedSmoothing);
            }

            MoveBy(move);
        }

        /// <summary>Lets go: the globe keeps the drag's speed.</summary>
        public void Release() => _grabbed = false;

        /// <summary>Turns by <paramref name="cellsPerSecond"/> for <paramref name="deltaSeconds"/> (the keys); stops a spin.</summary>
        public void Turn(Vector2 cellsPerSecond, float deltaSeconds)
        {
            if (cellsPerSecond == Vector2.zero)
            {
                return;
            }

            Velocity = Vector2.zero;
            MoveBy(cellsPerSecond * deltaSeconds);
        }

        /// <summary>One frame of a free spin (nothing while held).</summary>
        public void Step(float deltaSeconds)
        {
            if (_grabbed || deltaSeconds <= 0f || Velocity == Vector2.zero)
            {
                return;
            }

            MoveBy(Velocity * deltaSeconds);
            if (Friction > 0f)
            {
                Velocity *= Mathf.Exp(-Friction * deltaSeconds);
                if (Velocity.magnitude < RestCellsPerSecond)
                {
                    Velocity = Vector2.zero;
                }
            }
        }

        /// <summary>Moves the centre to <paramref name="centre"/> at once (a scripted turn), keeping the parallax count.</summary>
        public void MoveTo(Vector2 centre) => MoveBy(GlobeProjection.WrapDelta(Centre, centre, Side));

        /// <summary>Stops the spin.</summary>
        public void Stop() => Velocity = Vector2.zero;

        private void MoveBy(Vector2 cells)
        {
            Travelled += cells;
            Centre = GlobeProjection.Wrap(Centre + cells, Side);
        }
    }
}
