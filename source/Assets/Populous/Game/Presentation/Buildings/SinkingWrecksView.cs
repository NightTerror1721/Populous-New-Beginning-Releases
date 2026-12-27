using System;
using Populous.Core.Identity;
using Populous.Presentation.Entities;
using Populous.Presentation.Models;
using Populous.Presentation.People;
using Populous.Simulation;
using Populous.Simulation.Buildings;
using UnityEngine;

namespace Populous.Presentation.Buildings
{
    /// <summary>
    /// Draws the wrecks of sunk buildings (<see cref="SinkingWrecks"/>; the original internal thing 19, which keeps its
    /// building's model): the building's own model in its owner's colours and with its stage's faces, where the simulation puts
    /// it, turned to its wobbling yaw and tipped by its pitch and roll (world axes: pitch toward +Z, roll toward −X), sliding
    /// one turn behind. It goes under the water as the sea surface covers it, its points at the sea's level splashing
    /// (<see cref="ModelViewContext.Splashes"/>). No allocation per frame.
    /// </summary>
    public sealed class SinkingWrecksView : IDisposable
    {
        private const float DegreesPerStep = 360f / 2048f;
        private static readonly int StageId = Shader.PropertyToID("_Stage");

        private readonly ModelViewContext _context;
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();

        /// <summary>A view drawing with the model materials of <paramref name="context"/>.</summary>
        public SinkingWrecksView(ModelViewContext context)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
        }

        /// <summary>Wrecks drawn by the last refresh (tests and the debug panel).</summary>
        public int Drawn { get; private set; }

        /// <summary>Draws the wrecks for this frame; <paramref name="alpha"/> = the run's progress into the next tick.</summary>
        public void Refresh(IWorldView world, in CameraFrame frame, float alpha)
        {
            Drawn = 0;
            ISinkingWrecksView wrecks = world?.Wrecks;
            if (wrecks == null || wrecks.Count == 0)
            {
                return;
            }

            int ticksPerTurn = Math.Max(1, world.Definitions.Converter.TicksPerUnit);
            long tick = Math.Max(0, world.Tick - 1);
            float slide = Mathf.Clamp01(((tick % ticksPerTurn) + Mathf.Clamp01(alpha)) / ticksPerTurn);
            float unitsPerHeight = _context.Scale.UnitsPerHeight;
            long turn = world.Tick / ticksPerTurn;
            for (int i = 0; i < wrecks.Count; i++)
            {
                ref readonly SinkingWreck w = ref wrecks[i];
                ModelLook look = _context.LookOf(EntityKind.Building, w.Definition, w.Variant);
                ModelShape shape = look.Get(_context.ChoiceOf(EntityKind.Building, w.Definition, w.Variant, w.Origin), _context.LayerOf(w.Owner));
                if (shape == null || shape.IsSprite || shape.Mesh == null)
                {
                    continue;
                }

                Vector2 now = frame.NearestCopy(PersonViewContext.CellsOf(w.Position.RawX, w.Position.RawZ));
                Vector2 before = frame.NearestCopy(PersonViewContext.CellsOf(w.PreviousPosition.RawX, w.PreviousPosition.RawZ));
                Vector2 cells = (now - before).sqrMagnitude > 4f ? now : Vector2.Lerp(before, now, slide);
                if (!frame.IsInView(cells))
                {
                    continue;
                }

                // The model's place on its shape, as the building stood.
                cells += shape.OffsetCells(w.Quarter);
                var origin = new Vector3(cells.x, Mathf.Lerp(w.PreviousAltitude, w.Altitude, slide) * unitsPerHeight, cells.y);
                Quaternion rotation = Tilt(HunterBodiesView.SlideAngle(w.PreviousPitch, w.Pitch, slide), HunterBodiesView.SlideAngle(w.PreviousRoll, w.Roll, slide))
                    * Quaternion.Euler(0f, HunterBodiesView.SlideAngle(w.PreviousYaw, w.Yaw, slide) * DegreesPerStep, 0f);
                Matrix4x4 matrix = Matrix4x4.TRS(origin, rotation, Vector3.one);
                Material[] materials = _context.MaterialsFor(shape.Mesh, w.Owner);
                _block.Clear();
                _block.SetFloat(StageId, w.Stage);
                _block.SetFloat(ModelViewContext.FogMoverId, 1f);
                for (int sub = 0; sub < shape.Mesh.subMeshCount && sub < materials.Length; sub++)
                {
                    Graphics.DrawMesh(shape.Mesh, matrix, materials[sub], 0, null, sub, _block);
                }

                Drawn++;

                _context.Splashes.Emit(world.Map, _context.PointsOf(shape.Mesh), rotation, shape.OffsetCells(w.Quarter), w.Position,
                    Mathf.Lerp(w.PreviousAltitude, w.Altitude, slide), 0, unitsPerHeight, turn);
            }
        }

        /// <summary>The tip of a wreck: <paramref name="pitch"/> toward +Z, then <paramref name="roll"/> toward −X (steps).</summary>
        public static Quaternion Tilt(float pitch, float roll) =>
            Quaternion.AngleAxis(roll * DegreesPerStep, Vector3.forward) * Quaternion.AngleAxis(pitch * DegreesPerStep, Vector3.right);

        /// <inheritdoc />
        public void Dispose()
        {
        }
    }
}
