using System;
using Populous.Core.Spatial;
using Populous.Presentation.Entities;
using Populous.Presentation.Selection;
using Populous.Presentation.Terrain;
using Populous.Simulation;
using Populous.Simulation.Terrain;
using UnityEngine;

namespace Populous.Presentation.Spells
{
    /// <summary>
    /// Draws the outline of the cell a chosen spell will land on (<see cref="SpellTargetCell"/>) over the scene: a golden line
    /// with a dark one under it, on the ground, hidden by what is nearer like the range ring's dots
    /// (<see cref="SpellRangeRingView.DepthPullCells"/>). One screen mesh a frame; no allocation per frame.
    /// </summary>
    public sealed class SpellTargetCellView : IDisposable
    {
        private const float LinePixels = 2f;
        private const float ShadowPixels = 4f;

        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private static readonly Color32 LineColour = new Color32(255, 214, 96, 230);
        private static readonly Color32 ShadowColour = new Color32(0, 0, 0, 110);

        private readonly Camera _camera;
        private readonly Material _material;
        private readonly ScreenMesh _mesh = new ScreenMesh("Spell target cell", SpellTargetCell.Points * 8);
        private readonly MaterialPropertyBlock _properties = new MaterialPropertyBlock();
        private readonly Vector2[] _screen = new Vector2[SpellTargetCell.Points];
        private readonly float[] _depth = new float[SpellTargetCell.Points];

        /// <summary>An outline over <paramref name="camera"/> drawn with <paramref name="material"/> (the range ring's, depth tested; the caller's).</summary>
        public SpellTargetCellView(Camera camera, Material material)
        {
            _camera = camera;
            _material = material;
            _properties.SetTexture(MainTexId, Texture2D.whiteTexture);
        }

        /// <summary>
        /// Draws the outline of the cell of <paramref name="target"/> for this frame's camera, its lines scaled by
        /// <paramref name="pixelScale"/>. Nothing when part of it is behind the camera.
        /// </summary>
        public void Show(IWorldView world, WorldCoord target, in ScreenProjector projector, in CameraFrame frame, TerrainScale scale, float pixelScale)
        {
            _mesh.Begin();
            MapMetrics metrics = world.Map.Metrics;
            CellCoord cell = metrics.CellOf(target);
            var ground = new TerrainSampler(world.Map);

            // The copy of the map nearest to the camera, taken once at the centre: the corners stay together at the map's edge.
            var centre = new Vector2(cell.X + 0.5f, cell.Z + 0.5f);
            Vector2 shift = frame.NearestCopy(centre) - centre;
            for (int i = 0; i < SpellTargetCell.Points; i++)
            {
                (int x, int z) = SpellTargetCell.Outline(cell, i);
                int height = ground.HeightAt(metrics.Wrap(WorldCoord.FromUnits(x, z)));
                var drawn = new Vector3(((float)x / MapMetrics.UnitsPerCell) + shift.x, scale.HeightToUnits(height),
                    ((float)z / MapMetrics.UnitsPerCell) + shift.y);
                if (!projector.TryProject(frame.Bend(drawn), out _screen[i], out _depth[i]))
                {
                    return;
                }
            }

            Lines(ShadowPixels * pixelScale, ShadowColour);
            Lines(LinePixels * pixelScale, LineColour);
            _mesh.Draw(_camera, _material, _properties);
        }

        /// <summary>Destroys the mesh (the material belongs to the caller).</summary>
        public void Dispose() => _mesh.Dispose();

        private void Lines(float width, Color32 colour)
        {
            for (int i = 0; i < SpellTargetCell.Points; i++)
            {
                int next = (i + 1) % SpellTargetCell.Points;
                Vector2 along = (_screen[next] - _screen[i]).normalized * (width / 2f);
                var across = new Vector2(-along.y, along.x);
                _mesh.Depth = Mathf.Max(_depth[i] - SpellRangeRingView.DepthPullCells, 0f);
                int a = _mesh.AddVertex(_screen[i] - across, Vector2.zero, colour);
                int b = _mesh.AddVertex(_screen[i] + across, Vector2.zero, colour);
                _mesh.Depth = Mathf.Max(_depth[next] - SpellRangeRingView.DepthPullCells, 0f);
                int c = _mesh.AddVertex(_screen[next] + across, Vector2.zero, colour);
                int d = _mesh.AddVertex(_screen[next] - across, Vector2.zero, colour);
                _mesh.AddTriangle(a, b, c);
                _mesh.AddTriangle(a, c, d);
            }
        }
    }
}
