using System;
using Populous.App.Matches;
using Populous.Core.Serialization;
using Populous.Presentation.Cameras;

namespace Populous.App.Saving
{
    /// <summary>
    /// The camera part of a save (plan F17.3 §3.4 J, S.6): where the planet camera looks (focus, heading, zoom, tilt).
    /// It comes back at rest: speeds and carried fractions are not kept.
    /// </summary>
    public sealed class CameraSavePart : IMatchSavePart
    {
        /// <summary>Part id in the save.</summary>
        public const string Id = "camera";

        private const ushort Version = 1;
        private const int MaxFocus = 1 << 24;

        private readonly Func<PlanetCameraState> _get;
        private readonly Action<PlanetCameraState> _set;

        /// <summary>A part reading the camera with <paramref name="get"/> and placing it with <paramref name="set"/>.</summary>
        public CameraSavePart(Func<PlanetCameraState> get, Action<PlanetCameraState> set)
        {
            _get = get ?? throw new ArgumentNullException(nameof(get));
            _set = set ?? throw new ArgumentNullException(nameof(set));
        }

        /// <summary>A part for <paramref name="camera"/>.</summary>
        public static CameraSavePart For(PlanetCamera camera) => new CameraSavePart(() => camera.State, s => camera.SetState(s));

        /// <inheritdoc/>
        public string PartId => Id;

        /// <inheritdoc/>
        public byte[] Save()
        {
            PlanetCameraState state = _get();
            var writer = new StateWriter(64);
            writer.BeginBlock(Id, Version);
            writer.Add(state.FocusX);
            writer.Add(state.FocusZ);
            writer.Add(state.Heading);
            writer.Add(state.Zoom);
            writer.Add(state.TiltSteps);
            writer.EndBlock();
            return writer.ToArray();
        }

        /// <inheritdoc/>
        public void Load(ReadOnlySpan<byte> data)
        {
            var reader = new StateReader(data.ToArray());
            reader.EnterBlock(Id, Version);
            int focusX = reader.ReadInt();
            int focusZ = reader.ReadInt();
            int heading = reader.ReadInt();
            int zoom = reader.ReadInt();
            int tilt = reader.ReadInt();
            reader.LeaveBlock();
            if (focusX < 0 || focusX >= MaxFocus || focusZ < 0 || focusZ >= MaxFocus)
            {
                throw new StateFormatException("camera: focus " + focusX + ", " + focusZ);
            }

            if (heading < 0 || heading > 2047 || zoom < -PlanetCameraController.MaxZoom || zoom > PlanetCameraController.MaxZoom
                || tilt < 0 || tilt > 4096)
            {
                throw new StateFormatException("camera: heading " + heading + ", zoom " + zoom + ", tilt " + tilt);
            }

            _set(new PlanetCameraState { FocusX = focusX, FocusZ = focusZ, Heading = heading, Zoom = zoom, TiltSteps = tilt });
        }
    }
}
