using Populous.Core.Identity;
using Populous.Core.Spatial;

namespace Populous.Presentation.Cameras
{
    /// <summary>
    /// The camera following a person (the original <c>COMMAND_TRACKING</c> 0x60, key #, and Shift + # the nearest own Angel of
    /// Death 0x61): the view's centre goes to the person each rendered frame, 0x800 units a frame when farther than 0x800, onto
    /// it when nearer than 0x40, else up to 0x180 ((scroll speed 1 + 1) · 0xc0); it stops when the person dies or leaves the
    /// tribes, after more than 8 frames out of sight (inside a building or a vehicle), and when the camera is moved (as do the
    /// camera keys). Frames are the original's at <see cref="FramesPerSecond"/>, scaled by the real frame time. Pure.
    /// </summary>
    public sealed class CameraTracking
    {
        /// <summary>Beyond this distance the centre moves <see cref="FarUnits"/> a frame (0x800).</summary>
        public const int FarUnits = 0x800;

        /// <summary>Nearer than this the centre goes onto the person (0x40).</summary>
        public const int SnapUnits = 0x40;

        /// <summary>The step a frame between the two (0x180).</summary>
        public const int StepUnits = 0x180;

        /// <summary>Frames out of sight tolerated.</summary>
        public const int HiddenFrames = 8;

        /// <summary>The original's frames a second the steps are counted in (as <see cref="PlanetCameraSettings.PanFramesPerSecond"/>).</summary>
        public const float FramesPerSecond = 40f;

        private float _hidden; // original frames out of sight

        /// <summary>The person followed, None when off.</summary>
        public EntityId Target { get; private set; } = EntityId.None;

        /// <summary>True while following.</summary>
        public bool Active => !Target.IsNone;

        /// <summary>Follows <paramref name="target"/> (None stops).</summary>
        public void Start(EntityId target)
        {
            Target = target;
            _hidden = 0f;
        }

        /// <summary>Stops following.</summary>
        public void Stop() => Target = EntityId.None;

        /// <summary>
        /// One rendered frame of <paramref name="deltaSeconds"/>: false (and stopped) when the person is gone
        /// (<paramref name="present"/> false) or hidden too long; else <paramref name="next"/> is the view's new centre.
        /// </summary>
        public bool Step(in MapMetrics metrics, WorldCoord focus, WorldCoord at, bool present, bool hidden, float deltaSeconds, out WorldCoord next)
        {
            next = focus;
            if (!Active)
            {
                return false;
            }

            _hidden = hidden ? _hidden + (deltaSeconds * FramesPerSecond) : 0f;
            if (!present || _hidden > HiddenFrames)
            {
                Stop();
                return false;
            }

            next = Follow(in metrics, focus, at, deltaSeconds * FramesPerSecond);
            return true;
        }

        /// <summary>The centre after <paramref name="frames"/> original frames of following from <paramref name="focus"/> to <paramref name="at"/>.</summary>
        public static WorldCoord Follow(in MapMetrics metrics, WorldCoord focus, WorldCoord at, float frames)
        {
            int distance = metrics.DistanceUnits(focus, at);
            if (distance < SnapUnits)
            {
                return metrics.Wrap(at);
            }

            float move = (distance > FarUnits ? FarUnits : StepUnits) * frames;
            if (move >= distance)
            {
                return metrics.Wrap(at);
            }

            WorldOffset offset = metrics.Offset(focus, at);
            float part = move / distance;
            var step = WorldOffset.FromRaw((int)(offset.RawX * part), (int)(offset.RawZ * part));
            return metrics.Wrap(focus + step);
        }
    }
}
