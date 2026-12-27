using Populous.Core.Identity;
using Populous.Presentation.Entities;
using Populous.Presentation.Selection;
using Populous.Simulation;
using Populous.Simulation.Entities;
using UnityEngine;
using EntityId = Populous.Core.Identity.EntityId;

namespace Populous.Presentation.People
{
    /// <summary>
    /// One person on screen (plan F5.6): a quad standing on the unit's foot point, showing the sheet cell of its look, tribe,
    /// pose, direction (<see cref="SpriteDirection"/>) and frame (<see cref="PersonAnimationClock"/>). Since the rendering audit
    /// (#2) it has no GameObject or renderer: each refresh adds it to the context's <see cref="PersonBatch"/>, which draws every
    /// person of a sheet in one call with <c>Populous/EntitySpriteBatch</c>. Pooled by <see cref="EntityViewRegistry"/>. Since
    /// F6.3 it gives the picker its rectangle on screen (<see cref="PersonBillboard"/>, the CPU twin of the shader's quad).
    /// </summary>
    public sealed class PersonView : IEntityPresenter, IScreenPickable
    {

        /// <summary>
        /// Depth pull towards the eye of a body in the sea, cells: enough that neither the swell in front nor the sea line cuts it,
        /// as the 1.5 draws it whole at the surface (only <c>_WaterCut</c> hides what has sunk).
        /// </summary>
        public const float InSeaDepthBias = 1f;

        /// <summary>More depth pull for each cell a drowning body has sunk (cells per cell).</summary>
        public const float SunkDepthBias = 4f;

        /// <summary>The people's depth pull on land (EntitySprite's default).</summary>
        public const float OnLandDepthBias = 0.125f;

        /// <summary>The fade of a faint person (invisible or ghost, to its own tribe): the 1.5's ghost alpha 0x55 = a fade of 170.</summary>
        public const float FaintFade = 170f / 255f;

        private readonly PersonViewContext _context;

        /// <summary>A hidden view drawing into <paramref name="context"/>'s batch.</summary>
        public PersonView(PersonViewContext context)
        {
            _context = context ?? throw new System.ArgumentNullException(nameof(context));
        }

        /// <inheritdoc />
        public EntityId Id { get; private set; }

        /// <summary>The sprite drawn now (tests and tools).</summary>
        public Sprite Shown => Drawn ? _context.Tables.SpriteOf(Cell) : null;

        /// <summary>True when the last refresh drew it (tests and tools).</summary>
        public bool Drawn => Cell >= 0;

        // This frame's cell (−1: not drawn), from the context's output by slot (plan F18.1 P6: written here or by the people job).
        private int Cell => Id.IsNone ? -1 : _context.Output.CellAt(Id.Index);

        /// <inheritdoc />
        public void Show(EntityId id)
        {
            Id = id;
            _context.Output.Set(id.Index, -1, default); // a reused slot shows nothing until it is refreshed
        }

        /// <inheritdoc />
        public void Hide()
        {
            if (!Id.IsNone)
            {
                _context.Output.Set(Id.Index, -1, default);
            }

            Id = EntityId.None;
        }

        /// <summary>
        /// True when <paramref name="unit"/> (<paramref name="id"/>) is drawn blended between its previous and current
        /// transform, <paramref name="alpha"/> then the blend: the runner's alpha while it moved in the last tick, or the slide
        /// over the whole turn for what is put in place once a turn (held by a flying hunter, carried round a whirlwind,
        /// drowning, a body under the sea). Shared by everything drawn where a person is (the range ring follows the shaman).
        /// </summary>
        public static bool IsDrawnMoving(IWorldView world, EntityId id, in UnitData unit, ref float alpha) =>
            PersonFrame.IsDrawnMoving(in unit, world.Carries != null && world.Carries.IsCarried(id), world.Tick,
                world.Definitions.Converter.TicksPerUnit, ref alpha);

        /// <inheritdoc />
        public void Refresh(IWorldView world, int slot, float alpha, in CameraFrame camera)
        {
            // The context's sets are this frame's (filled by the people views before the people are drawn).
            PersonFrameSettings frame = PersonFrameSettings.Of(world, in camera, alpha, _context.Viewer, _context.Scale.UnitsPerHeight);
            ref readonly UnitData unit = ref world.Entities.Units.Read(slot);
            bool drawn = PersonFrame.Compute(in unit, Id.Raw, in frame, _context.Sets.Sets, in _context.Tables.Tables,
                out PersonBatch.Instance instance, out int cell);
            _context.Output.Camera = camera;
            _context.Output.Set(slot, drawn ? cell : -1, in instance);
            if (drawn)
            {
                _context.Batch.Add(_context.Tables.Tables.Cells[cell].Group, in instance);
            }
        }

        /// <inheritdoc />
        public bool TryGetScreenRect(in ScreenProjector projector, out ScreenRect rect)
        {
            rect = default;
            int cell = Cell;
            if (cell < 0 || !_context.Drawing || !PersonBatch.Supported)
            {
                return false;
            }

            PersonBatch.Instance drawn = _context.Output.InstanceAt(Id.Index);
            var foot = new Vector3(drawn.Foot.x, drawn.Foot.y, drawn.Foot.z);
            Vector4 quad = drawn.Quad;
            CameraFrame frame = _context.Output.Camera;

            float depth = PersonBillboard.FootDepth(foot, frame);
            float scale = PersonSizingShader.ScaleAt(_context.Sizing, depth, _context.FocusDepth);
            Vector3 bentFoot = frame.Bend(foot);
            float xMin = float.MaxValue;
            float yMin = float.MaxValue;
            float xMax = float.MinValue;
            float yMax = float.MinValue;
            for (int corner = 0; corner < 4; corner++)
            {
                Vector3 world = PersonBillboard.Corner(bentFoot, frame, quad, scale, corner & 1, corner >> 1);
                if (!projector.TryProject(world, out Vector2 screen, out _))
                {
                    return false; // a corner behind the eye: not pickable
                }

                xMin = Mathf.Min(xMin, screen.x);
                yMin = Mathf.Min(yMin, screen.y);
                xMax = Mathf.Max(xMax, screen.x);
                yMax = Mathf.Max(yMax, screen.y);
            }

            rect = new ScreenRect(xMin, yMin, xMax, yMax, depth);
            return true;
        }
    }
}
