using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Data.Definitions;
using Populous.Presentation.Entities;
using Populous.Presentation.People;
using Populous.Simulation;
using Populous.Simulation.Entities;
using Populous.Simulation.Hunters;
using UnityEngine;

namespace Populous.Presentation.Models
{
    /// <summary>
    /// Draws the flying hunters' bodies (the Angel of Death: the original draws no person, but its type-6 body thing, object
    /// 0x45 flying / 0x3e diving), from <see cref="HunterState"/> read only: the pose's model of the level's model set
    /// (<c>models.json</c> unit binding, choice = pose, layer = the owner's tribe colours), its keyframes on the body's counter
    /// (morph slot: keyframe = counter / 4, the frame between two keyframes drawn part of the way; a held shape stays on its
    /// keyframe), turned by heading, roll and pitch (in the original: Rx(pitch), then Rz(roll), then the heading), at the
    /// body's own size while it appears or fades, gone once its faces flew off. The body moves on the hunter's own turn (one
    /// tick of the turn's ticks); everything slides one turn behind over the whole turn at the frame rate
    /// (<see cref="TurnSlide"/>): position, altitude and heading (the 1.5 interpolates these), and also pitch, roll and its
    /// size while it appears or fades. The keyframe counter runs on the animation tick in real time as the original's (not the
    /// world update: <see cref="HunterWingClock"/>, +4 a tick, 30 ticks a second, a wing beat 0.4 s), continuous so the wings'
    /// morph is blended between keyframes each frame. Moved on another tick (a statue's shake), it slides over the turn from
    /// that tick. No allocation a frame once each hunter's mesh exists.
    /// </summary>
    public sealed class HunterBodiesView : IDisposable
    {
        private const float DegreesPerStep = 360f / 2048f;

        private readonly ModelViewContext _context;
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private readonly Dictionary<Mesh, SourceMesh> _sources = new Dictionary<Mesh, SourceMesh>();
        private BodyMesh[] _bodies = new BodyMesh[16];
        private readonly HunterWingClock _wings = new HunterWingClock();

        /// <summary>A view drawing with <paramref name="context"/>'s looks and materials.</summary>
        public HunterBodiesView(ModelViewContext context)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
        }

        /// <summary>Bodies drawn last frame.</summary>
        public int Drawn { get; private set; }

        /// <summary>The wings' animation clock (read-only use: tests).</summary>
        public HunterWingClock Wings => _wings;

        /// <summary>
        /// Draws every hunter's body this frame (<paramref name="alpha"/>: the part of the tick gone; <paramref name="now"/>: real
        /// time in seconds, negative = the unscaled clock; <paramref name="paused"/>: the wings hold, as the original's anim tick).
        /// </summary>
        public void Refresh(IWorldView world, in CameraFrame frame, float alpha, double now = -1, bool paused = false)
        {
            Drawn = 0;
            _wings.Advance(now < 0 ? Time.unscaledTimeAsDouble : now, paused);
            IFlyingHuntersView hunters = world?.Hunters;
            if (hunters == null || hunters.Count == 0)
            {
                return;
            }

            if (_bodies.Length < hunters.SlotCount)
            {
                Array.Resize(ref _bodies, hunters.SlotCount);
            }

            for (int slot = 0; slot < hunters.SlotCount; slot++)
            {
                ref readonly HunterState s = ref hunters.Read(slot);
                if (s.Unit.IsNone || !world.Entities.IsAlive(s.Unit))
                {
                    continue;
                }

                if (Draw(world, in s, slot, in frame, alpha))
                {
                    Drawn++;
                }
            }
        }

        /// <summary>
        /// Where body <paramref name="s"/> is drawn at counter <paramref name="counter"/> (fractional:
        /// <see cref="HunterWingClock"/>): frame = counter / 4 of the cycle, its keyframe, the next one and the part of the
        /// way, continuous between the frames (frozen: the keyframe of the whole frame, no part); −1 when the model does not
        /// animate.
        /// </summary>
        public static int KeyframeOf(in HunterState s, Populous.Data.Appearance.ModelFrames frames, float counter, out int next, out float part)
        {
            next = -1;
            part = 0f;
            if (frames == null)
            {
                return -1;
            }

            float frame = counter * 0.25f;
            int whole = Mathf.FloorToInt(frame);
            int key = frames.KeyframeOf(whole, out int step, out int of);
            next = (key + 1) % frames.Count;
            part = s.BodyFrozen || of <= 0 ? 0f : Mathf.Clamp01((step + (frame - whole)) / of);
            return key;
        }

        /// <summary>
        /// The part of its turn a unit with <paramref name="seed"/> is drawn at (one turn behind: 0 when its turn just ran, 1 at
        /// its next one; UnitTurn: it acts where (tick + seed) % ticks a turn = 0), <paramref name="lastTick"/> = the last tick
        /// run, <paramref name="alpha"/> = the part of the next tick gone; <paramref name="turnTick"/> = the tick its last turn ran on.
        /// </summary>
        public static float TurnSlide(long lastTick, byte seed, int ticksPerTurn, float alpha, out long turnTick)
        {
            int n = Math.Max(1, ticksPerTurn);
            long into = (((lastTick + seed) % n) + n) % n;
            turnTick = lastTick - into;
            return Mathf.Clamp01((into + Mathf.Clamp01(alpha)) / n);
        }

        /// <summary>
        /// Where hunter <paramref name="unit"/>'s body is drawn this frame (cells on the copy nearest the camera, altitude in height
        /// units, heading in steps), slid one turn behind from where its last turn found it to where it left it when it flew on
        /// that turn (else where it is); returns the part of its turn drawn (<see cref="TurnSlide"/>).
        /// </summary>
        public static float PlaceOf(IWorldView world, in UnitData unit, in CameraFrame frame, float alpha, out Vector2 cells, out float altitude,
            out float heading)
        {
            ref readonly EntityTransform place = ref unit.Transform;
            int ticksPerTurn = world.Definitions.Converter.TicksPerUnit;
            float t = TurnSlide(world.Tick - 1, unit.TurnSeed, ticksPerTurn, alpha, out _);

            // Moved on its turn (the flight) or on another tick (a statue's shake): slid over the turn from that tick on.
            bool moving = EntityInterpolation.IsMovingThisTurn(in place, world.Tick - 1, ticksPerTurn, alpha, out float m);
            Vector2 now = frame.NearestCopy(PersonViewContext.CellsOf(place.Position.RawX, place.Position.RawZ));
            Vector2 before = frame.NearestCopy(PersonViewContext.CellsOf(place.PreviousPosition.RawX, place.PreviousPosition.RawZ));
            cells = EntityInterpolation.Cells(before, now, moving, m);
            altitude = EntityInterpolation.Altitude(in place, moving, m);
            heading = moving ? SlideAngle(place.PreviousHeading.Steps, place.Heading.Steps, m) : place.Heading.Steps;
            return t;
        }

        /// <summary>The body's size against its object's own (0 = not drawn yet; 1 = its own).</summary>
        public static float SizeOf(in HunterState s, UnitBody body) => SizeOf(s.BodyScale, body);

        /// <summary>
        /// The body's size <paramref name="slide"/> of the way through its turn: from last turn's size on to this turn's (growing
        /// while it appears, shrinking while it fades); none at once when it has none now.
        /// </summary>
        public static float SizeAt(in HunterState s, UnitBody body, float slide)
        {
            float now = SizeOf(s.BodyScale, body);
            return now <= 0f ? 0f : Mathf.Lerp(SizeOf(s.PreviousBodyScale, body), now, slide);
        }

        private static float SizeOf(int scale, UnitBody body) =>
            scale < 0 ? 1f : body != null && body.Scale > 0 ? scale / (float)body.Scale : scale / 256f;

        /// <summary>
        /// The body's turn in the view: heading about up, then roll about ahead, then pitch about across, in steps (a turn =
        /// 2,048).
        /// </summary>
        public static Quaternion RotationOf(float heading, float pitch, float roll) =>
            Quaternion.Euler(0f, heading * DegreesPerStep, 0f) * Quaternion.AngleAxis(roll * DegreesPerStep, Vector3.forward)
            * Quaternion.AngleAxis(pitch * DegreesPerStep, Vector3.right);

        /// <summary>From <paramref name="from"/> to <paramref name="to"/> the short way round by <paramref name="t"/> (steps).</summary>
        public static float SlideAngle(int from, int to, float t)
        {
            int d = ((to - from + 1024) & 2047) - 1024;
            return from + (d * t);
        }

        /// <inheritdoc />
        public void Dispose()
        {
            for (int i = 0; i < _bodies.Length; i++)
            {
                _bodies[i]?.Dispose();
                _bodies[i] = null;
            }

            _sources.Clear();
        }

        private bool Draw(IWorldView world, in HunterState s, int slot, in CameraFrame frame, float alpha)
        {
            HunterRules rules = world.Definitions.Source.Behaviour.Hunter;
            float counter = _wings.CounterOf(slot, in s, rules.BodyFrameStep, rules.BodyFrameWrap); // runs on, drawn or not
            if (s.BodyGone)
            {
                return false;
            }

            ref readonly UnitData unit = ref world.Entities.Units.Read(s.Unit.Index);
            UnitBody body = world.Definitions.Source.Units[unit.Definition.Value].Body;
            if (SizeOf(in s, body) <= 0f)
            {
                return false;
            }

            ModelLook look = _context.LookOf(EntityKind.Unit, unit.Definition, 0);
            if (look.IsPlaceholder)
            {
                return false;
            }

            ModelShape shape = look.Get(s.BodyPose, _context.LayerOf(unit.Owner));
            if (shape == null || shape.IsSprite || shape.Mesh == null || !shape.Mesh.isReadable)
            {
                return false;
            }

            float t = PlaceOf(world, in unit, in frame, alpha, out Vector2 cells, out float altitude, out float heading);
            if (!frame.IsInView(cells))
            {
                return false;
            }

            var origin = new Vector3(cells.x, altitude * _context.Scale.UnitsPerHeight, cells.y);
            float size = SizeAt(in s, body, t);
            Quaternion rotation = RotationOf(heading, SlideAngle(s.PreviousPitch, s.Pitch, t), SlideAngle(s.PreviousRoll, s.Roll, t));
            BodyMesh mesh = _bodies[slot] ?? (_bodies[slot] = new BodyMesh());
            if (!mesh.Show(shape, SourceOf(shape.Mesh), in s, counter, this, frame))
            {
                return false;
            }

            _block.SetFloat(ModelViewContext.FogMoverId, 1f); // F13.12: only where the viewer sees
            Graphics.DrawMesh(mesh.Mesh, Matrix4x4.TRS(origin, rotation, new Vector3(size, size, size)), _context.MaterialFor(unit.Owner), 0, null, 0, _block);
            return true;
        }

        private SourceMesh SourceOf(Mesh mesh)
        {
            if (mesh == null)
            {
                return null;
            }

            if (!_sources.TryGetValue(mesh, out SourceMesh source))
            {
                source = mesh.isReadable ? new SourceMesh(mesh) : null; // read once per mesh
                _sources[mesh] = source;
            }

            return source;
        }

        // A mesh's data, read once.
        private sealed class SourceMesh
        {
            public SourceMesh(Mesh mesh)
            {
                Positions = mesh.vertices;
                Uvs = mesh.uv;
                Colours = mesh.colors32;
                Triangles = mesh.triangles;
            }

            public Vector3[] Positions { get; }

            public Vector2[] Uvs { get; }

            public Color32[] Colours { get; }

            public int[] Triangles { get; }
        }

        // One hunter's mesh: the pose's faces at the drawn keyframe (or between two), its points refilled in place each frame.
        private sealed class BodyMesh : IDisposable
        {
            private ModelShape _shape;
            private Vector3[] _positions;
            private int _key = int.MinValue;
            private int _next;
            private float _part = -1f;

            public BodyMesh()
            {
                Mesh = new Mesh { name = "Hunter body", hideFlags = HideFlags.DontSave };
                Mesh.MarkDynamic();
            }

            public Mesh Mesh { get; }

            public bool Show(ModelShape shape, SourceMesh source, in HunterState s, float counter, HunterBodiesView view, in CameraFrame frame)
            {
                if (source == null)
                {
                    return false;
                }

                if (shape != _shape)
                {
                    _shape = shape;
                    if (_positions == null || _positions.Length != source.Positions.Length)
                    {
                        _positions = new Vector3[source.Positions.Length]; // once per vertex count
                    }

                    Mesh.Clear();
                    Mesh.SetVertices(source.Positions);
                    Mesh.SetUVs(0, source.Uvs);
                    if (source.Colours != null && source.Colours.Length == source.Positions.Length)
                    {
                        Mesh.SetColors(source.Colours);
                    }

                    Mesh.SetTriangles(source.Triangles, 0, false);
                    _key = int.MinValue;
                }

                Mesh.bounds = new Bounds(frame.Position, Vector3.one * (4f * Mathf.Max(64f, frame.MapCells)));
                Mesh[] frames = shape.FrameMeshes;
                int key = KeyframeOf(in s, frames != null ? shape.Frames : null, counter, out int next, out float part); // blended each frame
                if (key < 0 || frames.Length != shape.Frames.Count)
                {
                    return true; // still: its own points
                }

                if (key == _key && next == _next && Mathf.Approximately(part, _part))
                {
                    return true;
                }

                SourceMesh a = view.SourceOf(frames[key]);
                SourceMesh b = view.SourceOf(frames[next]);
                if (a == null || b == null || a.Positions.Length != _positions.Length || b.Positions.Length != _positions.Length)
                {
                    return true;
                }

                for (int v = 0; v < _positions.Length; v++)
                {
                    _positions[v] = a.Positions[v] + ((b.Positions[v] - a.Positions[v]) * part);
                }

                Mesh.SetVertices(_positions);
                _key = key;
                _next = next;
                _part = part;
                return true;
            }

            public void Dispose()
            {
                if (Application.isPlaying)
                {
                    UnityEngine.Object.Destroy(Mesh);
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(Mesh);
                }
            }
        }
    }
}
