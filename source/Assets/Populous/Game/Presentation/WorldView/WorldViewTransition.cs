using UnityEngine;

namespace Populous.Presentation.WorldView
{
    /// <summary>
    /// The World View's timing. The original takes even(3·fps/4) frames (≈ 0.75 s) for the camera and 6 for the bend, ≈ 0.95 s;
    /// ours adds a crossfade and an effects' fade, so every stage is shorter to last the same in all. N to pull the 3D camera
    /// out top-down and north up (the sky fading into space and stars behind the map over its second half), the crossfade to
    /// the identical flat globe, the bend into the sphere at entry, then a fade of the effects. Leaving by a right click turns
    /// the globe to the cell over N with the bend relaxing over its second half; by Return only the bend relaxes (N / 2); then
    /// the swap and the 3D camera's dive back over N. Pure. The camera's height, tilt and heading are linear in time, as the
    /// original's; the rest is eased. <see cref="Style"/> can make it a plain crossfade or a cut.
    /// </summary>
    public sealed class WorldViewTransition
    {
        /// <summary>N in seconds.</summary>
        public const float DefaultStepSeconds = 0.45f;

        /// <summary>The bend at entry.</summary>
        public const float BendSeconds = 0.15f;

        /// <summary>The effects' fade.</summary>
        public const float FadeSeconds = 0.1f;

        /// <summary>The crossfade between the top-down 3D view and the flat globe.</summary>
        public const float SwapSeconds = 0.25f;

        /// <summary>
        /// The share of the swap that crossfades, both views flat; the bend's lead takes the rest under a whole globe, so the
        /// map never shows twice (flat through bent).
        /// </summary>
        public const float SwapFadeShare = 0.65f;

        /// <summary>The share of the bend done in the swap, after its crossfade (the rest in the bend stage, slowing to the sphere).</summary>
        public const float BendLead = 0.25f;

        /// <summary>Extra scale both views share at the far end of the crossfade (the map keeps receding into the globe).</summary>
        public const float SwapZoom = 0.15f;

        /// <summary>The share of the pull-out (and of the dive, from its start) over which space replaces the sky.</summary>
        public const float SkyFadeShare = 0.6f;

        /// <summary>The whole crossfade of <see cref="WorldViewStyle.Soft"/>.</summary>
        public const float SoftSeconds = 0.35f;

        private float _time;

        /// <summary>How it comes and goes; change it only while off.</summary>
        public WorldViewStyle Style { get; set; }

        /// <summary>N, seconds.</summary>
        public float StepSeconds { get; set; } = DefaultStepSeconds;

        /// <summary>The stage.</summary>
        public WorldViewPhase Phase { get; private set; }

        /// <summary>True from <see cref="Enter"/> until the dive back ends.</summary>
        public bool Active => Phase != WorldViewPhase.Off;

        /// <summary>True when the last <see cref="Leave"/> turns to a cell first.</summary>
        public bool TurnsFirst { get; private set; }

        /// <summary>Starts the entry (from off only).</summary>
        public bool Enter()
        {
            if (Phase != WorldViewPhase.Off)
            {
                return false;
            }

            if (Style == WorldViewStyle.None)
            {
                return EnterShown();
            }

            Start(Style == WorldViewStyle.Soft ? WorldViewPhase.SwapIn : WorldViewPhase.PullOut);
            return true;
        }

        /// <summary>Puts the globe up at once, with no entry (from off only): the level intro.</summary>
        public bool EnterShown()
        {
            if (Phase != WorldViewPhase.Off)
            {
                return false;
            }

            TurnsFirst = false;
            Start(WorldViewPhase.Globe);
            return true;
        }

        /// <summary>Starts leaving (from the globe only): <paramref name="turnFirst"/> turns to the picked cell first.</summary>
        public bool Leave(bool turnFirst)
        {
            if (Phase != WorldViewPhase.Globe)
            {
                return false;
            }

            TurnsFirst = turnFirst;
            Start(Style == WorldViewStyle.None ? WorldViewPhase.Dive // of no length: the next step is off
                : Style == WorldViewStyle.Soft ? WorldViewPhase.SwapOut
                : turnFirst ? WorldViewPhase.TurnTo : WorldViewPhase.Unbend);
            return true;
        }

        /// <summary>Stops at once (off).</summary>
        public void Cancel() => Start(WorldViewPhase.Off);

        /// <summary>Seconds to the end of the current stage.</summary>
        public float Remaining => Mathf.Max(0f, Duration(Phase) - _time);

        /// <summary>Advances <paramref name="deltaSeconds"/> (several stages if needed) and returns the frame.</summary>
        public WorldViewFrame Step(float deltaSeconds)
        {
            _time += Mathf.Max(0f, deltaSeconds);
            while (Phase != WorldViewPhase.Off && Phase != WorldViewPhase.Globe && _time >= Duration(Phase))
            {
                float over = _time - Duration(Phase);
                Start(Style == WorldViewStyle.Full ? Next(Phase) : NextShort(Phase));
                _time = over;
            }

            if (Phase == WorldViewPhase.Globe)
            {
                _time = 0f;
            }

            return Frame();
        }

        /// <summary>The frame now.</summary>
        public WorldViewFrame Frame()
        {
            float n = Duration(Phase);
            float t = n > 0f ? Mathf.Clamp01(_time / n) : 1f;
            float e = GlobeProjection.Ease(t);
            var f = new WorldViewFrame { Phase = Phase, Turn = TurnsFirst ? 1f : 0f, View = 1f };
            if (Style == WorldViewStyle.Soft && (Phase == WorldViewPhase.SwapIn || Phase == WorldViewPhase.SwapOut))
            {
                // The round globe over the still 3D view, space growing outside it.
                f.View = 0f;
                f.Globe = f.Space = f.Effects = Phase == WorldViewPhase.SwapIn ? e : 1f - e;
                f.Bend = 1f;
                f.SpaceBehind = true;
                return f;
            }

            switch (Phase)
            {
                case WorldViewPhase.Off:
                    f.Turn = 0f;
                    f.View = 0f;
                    break;
                case WorldViewPhase.PullOut:
                    f.Camera = t; // linear like the view, so the point below keeps its place; the swap carries the motion on
                    f.View = t; // Tilt and heading step linearly over N
                    f.Space = GlobeProjection.Ease(Mathf.Clamp01((t - (1f - SkyFadeShare)) / SkyFadeShare));
                    f.SpaceBehind = true;
                    f.Approach = 1f;
                    f.Turn = 0f;
                    break;
                case WorldViewPhase.SwapIn:
                    f.Camera = 1f;
                    f.Globe = GlobeProjection.Ease(t / SwapFadeShare);
                    f.Space = 1f;
                    f.SpaceBehind = true;
                    f.Approach = (1f - t) * (1f - t); // picks up the pull-out's speed, settles at the globe's scale
                    f.Bend = t > SwapFadeShare ? BendLead * Sq((t - SwapFadeShare) / (1f - SwapFadeShare)) : 0f; // once the globe is whole
                    f.Turn = 0f;
                    break;
                case WorldViewPhase.Bend:
                    f.Camera = 1f;
                    f.Globe = 1f;
                    f.Bend = BendLead + ((1f - BendLead) * (1f - Sq(1f - t)));
                    f.Space = 1f;
                    f.SpaceBehind = true; // the map stays under the shrinking globe's soft edge
                    f.Turn = 0f;
                    break;
                case WorldViewPhase.FadeIn:
                    f.Camera = 1f;
                    f.Globe = 1f;
                    f.Bend = 1f;
                    f.Space = 1f;
                    f.Effects = t;
                    f.Turn = 0f;
                    break;
                case WorldViewPhase.Globe:
                    f.Camera = 1f;
                    f.Globe = 1f;
                    f.Bend = 1f;
                    f.Space = 1f;
                    f.Effects = 1f;
                    f.Turn = 0f;
                    break;
                case WorldViewPhase.TurnTo:
                    f.Camera = 1f;
                    f.Globe = 1f;
                    f.Space = 1f;
                    f.Turn = e;
                    f.Bend = 1f - ((1f - BendLead) * GlobeProjection.Ease((t - 0.5f) * 2f)); // relaxes over the second half
                    f.SpaceBehind = t > 0.5f;
                    f.Effects = 1f - t;
                    break;
                case WorldViewPhase.Unbend:
                    f.Camera = 1f;
                    f.Globe = 1f;
                    f.Space = 1f;
                    f.SpaceBehind = true;
                    f.Bend = 1f - ((1f - BendLead) * t * t); // speeding up into the swap
                    f.Effects = 1f - t;
                    break;
                case WorldViewPhase.SwapOut:
                    f.Camera = 1f;
                    f.Globe = 1f - GlobeProjection.Ease((t - (1f - SwapFadeShare)) / SwapFadeShare); // whole until it is flat
                    f.Space = 1f;
                    f.SpaceBehind = true;
                    f.Approach = t * t; // speeding up into the dive
                    f.Bend = t < 1f - SwapFadeShare ? BendLead * Sq(1f - (t / (1f - SwapFadeShare))) : 0f;
                    break;
                case WorldViewPhase.Dive:
                    f.Camera = 1f - t;
                    f.View = 1f - t; // state 0xe: back to the saved tilt and heading linearly over N
                    f.Space = 1f - GlobeProjection.Ease(Mathf.Clamp01(t / SkyFadeShare));
                    f.SpaceBehind = true;
                    f.Approach = 1f;
                    break;
            }

            return f;
        }

        private static float Sq(float t) => t * t;

        /// <summary>The length of <paramref name="phase"/>, seconds.</summary>
        public float Duration(WorldViewPhase phase)
        {
            float n = Mathf.Max(0.05f, StepSeconds);
            if (Style != WorldViewStyle.Full)
            {
                return Style == WorldViewStyle.Soft && (phase == WorldViewPhase.SwapIn || phase == WorldViewPhase.SwapOut) ? SoftSeconds : 0f;
            }

            switch (phase)
            {
                case WorldViewPhase.PullOut:
                case WorldViewPhase.TurnTo:
                case WorldViewPhase.Dive:
                    return n;
                case WorldViewPhase.SwapIn:
                case WorldViewPhase.SwapOut:
                    return SwapSeconds;
                case WorldViewPhase.Bend:
                    return BendSeconds;
                case WorldViewPhase.FadeIn:
                    return FadeSeconds;
                case WorldViewPhase.Unbend:
                    return Mathf.Max(BendSeconds, 0.5f * n);
                default:
                    return 0f;
            }
        }

        private static WorldViewPhase Next(WorldViewPhase phase)
        {
            switch (phase)
            {
                case WorldViewPhase.PullOut: return WorldViewPhase.SwapIn;
                case WorldViewPhase.SwapIn: return WorldViewPhase.Bend;
                case WorldViewPhase.Bend: return WorldViewPhase.FadeIn;
                case WorldViewPhase.FadeIn: return WorldViewPhase.Globe;
                case WorldViewPhase.TurnTo: return WorldViewPhase.SwapOut; // the bend already relaxed over its second half
                case WorldViewPhase.Unbend: return WorldViewPhase.SwapOut;
                case WorldViewPhase.SwapOut: return WorldViewPhase.Dive;
                default: return WorldViewPhase.Off;
            }
        }

        // The soft and instant styles have one stage each way.
        private static WorldViewPhase NextShort(WorldViewPhase phase) =>
            phase == WorldViewPhase.SwapIn ? WorldViewPhase.Globe : WorldViewPhase.Off;

        private void Start(WorldViewPhase phase)
        {
            Phase = phase;
            _time = 0f;
        }
    }
}
