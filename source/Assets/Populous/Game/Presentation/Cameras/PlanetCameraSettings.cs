using System;
using UnityEngine;

namespace Populous.Presentation.Cameras
{
    /// <summary>
    /// Tuning of the planet camera. Move and turn speeds and the momentum are the original player camera's: a key sets the
    /// speed (no ramp) and, with momentum, a released key lets it glide to a stop. Speeds are per second, so the feel does not
    /// depend on the frame rate.
    /// </summary>
    [Serializable]
    public sealed class PlanetCameraSettings
    {
        [Header("Moving and turning (the original's player camera)")]
        [Tooltip("Cells per second moving forward, back or sideways (original: 15, i.e. 7,680 world units).")]
        public float MoveCellsPerSecond = 15f;
        [Tooltip("Angle steps per second turning (original: 640 of 2,048, a turn in 3.2 s).")]
        public float TurnStepsPerSecond = 640f;
        [Tooltip("Speed factor of fast mode (original: 4).")]
        public float FastFactor = 4f;

        [Header("Momentum (the original's Scroll Momentum option)")]
        [Tooltip("When a key is released the speed glides to a stop; off, it stops at once.")]
        public bool Momentum = true;
        [Tooltip("Scroll Momentum Amount, 1 – 16: each frame the speed is multiplied by (8 · amount + 120) / 256.")]
        [Range(1, 16)]
        public int MomentumAmount = 8;
        [Tooltip("Frames per second the factor is applied at (plan Q28), so the glide is the same at any frame rate.")]
        public float MomentumFrameRate = OriginalGlideFrameRate;

        /// <summary>The frame rate of <see cref="CameraGlide.Original"/>.</summary>
        public const float OriginalGlideFrameRate = 30f;

        /// <summary>The frame rate of <see cref="CameraGlide.Short"/> (the 1.5 applies the factor every rendered frame).</summary>
        public const float ShortGlideFrameRate = 144f;

        /// <summary>Sets the momentum to <paramref name="glide"/> (its amount stays).</summary>
        public void SetGlide(CameraGlide glide)
        {
            Momentum = glide != CameraGlide.None;
            MomentumFrameRate = glide == CameraGlide.Original ? OriginalGlideFrameRate : ShortGlideFrameRate;
        }

        [Header("Turning (the original's options)")]
        [Tooltip("Flip Rotation: the turn keys turn the other way.")]
        public bool FlipRotation;
        [Tooltip("Swap Rotate/Move: the turn keys move sideways, and turn with Ctrl held.")]
        public bool SwapRotateMove;

        [Header("Zoom")]
        [Tooltip("Distance: the eye moves closer or farther with a fixed angle (plan F3.21). Presets: the original's zoom, "
            + "which blends towards the zoomed-in and zoomed-out presets (tilt, lens and curvature change).")]
        public ZoomStyle ZoomStyle = ZoomStyle.Distance;
        [Tooltip("Distance zoom: the eye distance fully zoomed in, as a factor of the normal view's.")]
        public float MinDistanceFactor = 0.5f;
        [Tooltip("Distance zoom: the eye distance fully zoomed out, as a factor of the normal view's.")]
        public float MaxDistanceFactor = 2f;
        [Tooltip("Zoom units per second with a zoom key held (±8,192 is the full range).")]
        public float ZoomUnitsPerSecond = 3840f;
        [Tooltip("Preset zoom only: seconds without zoom input after which moving or turning returns the zoom to neutral (original: 81 updates).")]
        public float ZoomIdleSeconds = 2.7f;
        [Tooltip("Preset zoom only: zoom units per second of that return.")]
        public float ZoomReturnPerSecond = 7680f;

        [Header("Zoom-to pan (panel right clicks, messages, Alt + group)")]
        [Tooltip("Original frames per second the pan's per-frame profile is played at (the original's default frame cap: 40).")]
        public float PanFramesPerSecond = 40f;
        [Tooltip("Distances (world units) up to which the near / mid / far cruise speeds apply (original: 0x800, 0x1800, 0x3800).")]
        public int PanNearUnits = 0x800;
        public int PanMidUnits = 0x1800;
        public int PanFarUnits = 0x3800;
        [Tooltip("Cruise speeds in world units a frame (original: 0x100, 0x300, 0x600, beyond far 0x800).")]
        public int PanNearSpeed = 0x100;
        public int PanMidSpeed = 0x300;
        public int PanFarSpeed = 0x600;
        public int PanFarthestSpeed = 0x800;
        [Tooltip("The cruise speed drops by this until both ramps fit in the distance (original: 0x10).")]
        public int PanSpeedStep = 0x10;
        [Tooltip("Smallest step of the down ramp, world units (original: 4).")]
        public int PanMinStep = 4;
        [Tooltip("Up ramp, % of the cruise speed a frame.")]
        public int[] PanRampUp = { 6, 25, 65, 90 };
        [Tooltip("Down ramp, % of the cruise speed, each repeated as the distance allows.")]
        public int[] PanRampDown = { 100, 95, 85, 60, 45, 25, 12, 10, 6, 4, 2 };

        [Header("Level intro (the globe turns down onto the start)")]
        [Tooltip("A level starts on the globe, off the start position, and goes down onto it; off, it starts in the 3D view.")]
        public bool LevelIntro = true;
        [Tooltip("Cells east of the start the globe faces first (original: camera x + 0x2000 units = 16 cells; the 1.5 scales "
            + "it with the map, the same in cells).")]
        public float IntroOffsetCells = 16f;
        [Tooltip("Original frames the globe holds before it turns (original: 4).")]
        public int IntroHoldFrames = 4;
        [Tooltip("Original frames into the turn after which the game runs again (original: 16; it is paused until then).")]
        public int IntroPausedFrames = 16;

        [Header("Tilt (an addition: the original has no player tilt, plan F3.25)")]
        [Tooltip("Smallest angle below the horizontal, in degrees (the original's zoomed-out preset: 10.5).")]
        public float MinTiltDegrees = 10.5f;
        [Tooltip("Largest angle below the horizontal, in degrees (the original's zoomed-in preset: 55.5).")]
        public float MaxTiltDegrees = 55.5f;
        [Tooltip("Degrees per second with a tilt key held (unbound by default, rebindable).")]
        public float TiltDegreesPerSecond = 30f;
        [Tooltip("Tilt steps per Ctrl + wheel notch (2,048 steps a turn: 14 ≈ 2.5°).")]
        public float TiltStepsPerNotch = 14f;

        /// <summary>Tilt steps of <paramref name="degrees"/> below the horizontal (2,048 − degrees · 2,048 / 360).</summary>
        public static int TiltStepsOf(float degrees) => 2048 - (int)Math.Round(degrees * (2048f / 360f));

        /// <summary>
        /// The view for <paramref name="state"/>: <see cref="ViewForZoom"/>, and with the distance zoom the state's tilt
        /// (the preset zoom keeps interpolating the tilt, as the original).
        /// </summary>
        public ViewPreset ViewFor(in PlanetCameraState state, in ViewPreset normal, in ViewPreset positive, in ViewPreset negative)
        {
            ViewPreset view = ViewForZoom(state.ZoomLevel, normal, positive, negative);
            if (ZoomStyle == ZoomStyle.Distance && state.TiltSteps != 0)
            {
                view.TiltSteps = state.TiltSteps;
            }

            return view;
        }

        /// <summary>Per-frame momentum factor f / 256 with f = 8 · amount + 120.</summary>
        public float MomentumFactorPerFrame => ((8 * Math.Max(1, Math.Min(16, MomentumAmount))) + 120) / 256f;

        [Header("Mouse")]
        [Tooltip("Pixels from the screen edge where the mouse moves the view without turning (original: 1).")]
        public int EdgeScrollPixels = 1;
        [Tooltip("A middle-button drag that starts in this bottom fraction of the screen turns (original: 3/16).")]
        public float DragTurnBand = 3f / 16f;
        [Tooltip("Angle steps a turning drag turns per pixel (original: 1).")]
        public float DragTurnStepsPerPixel = 1f;
        [Tooltip("World units a moving drag moves per pixel (original: 12).")]
        public float DragUnitsPerPixel = 12f;
        [Tooltip("Zoom units per wheel notch (an addition: ±8,192 is the full range).")]
        public int ZoomUnitsPerNotch = 512;

        [Header("View presets (VCONFIG0.DAT, 640 × 480)")]
        public ViewPreset Normal = ViewPreset.OriginalNormal;
        public ViewPreset ZoomPositive = ViewPreset.OriginalZoomPositive;
        public ViewPreset ZoomNegative = ViewPreset.OriginalZoomNegative;

        [Tooltip("Pixels the pivot sits below the screen centre on a 480-pixel-high screen (original: 16).")]
        public float PivotBelowCentre = 16f;

        [Header("View by screen size (1.5, F3.20)")]
        [Tooltip("The 1.5 patch's view modes (VCONFIG1.DAT). When set, the mode of the screen replaces the three presets above, "
            + "and the focal length stays fixed in pixels, so a larger screen shows more of the planet. Empty = the original's 640 × 480 view.")]
        public ViewPresetTable PresetsByScreen;

        /// <summary>The view for zoom <paramref name="zoom"/> (−1,024 … 1,024) from a normal preset and its two extremes, by <see cref="ZoomStyle"/>.</summary>
        public ViewPreset ViewForZoom(int zoom, in ViewPreset normal, in ViewPreset positive, in ViewPreset negative) =>
            ZoomStyle == ZoomStyle.Distance
                ? ViewPreset.ForDistanceZoom(zoom, normal, MinDistanceFactor, MaxDistanceFactor)
                : ViewPreset.ForZoom(zoom, normal, positive, negative);
    }
}
