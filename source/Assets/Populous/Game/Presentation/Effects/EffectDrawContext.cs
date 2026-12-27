using System;
using System.Collections.Generic;
using Populous.Core.Spatial;
using Populous.Presentation.Entities;
using Populous.Presentation.People;
using Populous.Presentation.Terrain;
using Populous.Simulation.Terrain;
using UnityEngine;

namespace Populous.Presentation.Effects
{
    /// <summary>
    /// What every effect renderer shares: the strips, the ground and its scale, the quads, the view's rolls, this frame's camera
    /// and clocks (set by <see cref="EffectViewSystem.Refresh"/>), and the missing strips already reported.
    /// </summary>
    internal sealed class EffectDrawContext
    {
        private readonly HashSet<string> _reported = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>A context over <paramref name="grid"/> (null: no map, nothing tied to cells is drawn).</summary>
        public EffectDrawContext(EffectSpriteSet sprites, MapGrid grid, TerrainScale scale, EffectQuadPool quads)
        {
            Sprites = sprites;
            Grid = grid;
            Ground = new TerrainSampler(grid);
            Scale = scale;
            Quads = quads;
        }

        /// <summary>The imported strips.</summary>
        public EffectSpriteSet Sprites { get; }

        /// <summary>The map (null in a view without one).</summary>
        public MapGrid Grid { get; }

        /// <summary>Ground heights.</summary>
        public TerrainSampler Ground { get; }

        /// <summary>Height units to world units.</summary>
        public TerrainScale Scale { get; }

        /// <summary>The quads and the shared material and textures.</summary>
        public EffectQuadPool Quads { get; }

        /// <summary>The view's own rolls.</summary>
        public EffectRoll Roll { get; } = new EffectRoll();

        /// <summary>Cues and strips met that were not there (each logged once).</summary>
        public IReadOnlyCollection<string> Reported => _reported;

        /// <summary>This frame's camera.</summary>
        public CameraFrame Frame;

        /// <summary>This frame's sizing of camera-facing sprites.</summary>
        public PersonSizing Sizing;

        /// <summary>World units a sprite pixel at the focus.</summary>
        public float UnitsPerPixel;

        /// <summary>The camera's focus depth.</summary>
        public float FocusDepth;

        /// <summary>Frames of the 30-a-second animation clock run so far.</summary>
        public long AnimFrames;

        /// <summary>This frame's fraction of the tick in progress.</summary>
        public float Alpha = 1f;

        /// <summary>The match's tribe colours (plan F19.4.5), or null: the classic colours by tribe.</summary>
        public Populous.Data.Appearance.TribePalette Palette;

        /// <summary>The tick the last turn began with.</summary>
        public long TurnTick;

        /// <summary>The fraction of that turn drawn (moving things slide one turn behind).</summary>
        public float TurnSlide = 1f;

        /// <summary>The game turn drawn.</summary>
        public long ViewTurn;

        /// <summary>
        /// The fraction of <see cref="ViewTurn"/> drawn (0 when the shapes were last stepped, 1 at the next step): what a shape
        /// rebuilt once a turn slides by from last turn's points to this turn's.
        /// </summary>
        public float ViewSlide = 1f;

        /// <summary>Takes this frame's camera.</summary>
        public void SetCamera(in CameraFrame frame, PersonSizing sizing, float unitsPerPixel, float focusDepth)
        {
            Frame = frame;
            Sizing = sizing;
            UnitsPerPixel = unitsPerPixel;
            FocusDepth = focusDepth;
        }

        /// <summary>True the first time <paramref name="key"/> is reported.</summary>
        public bool FirstReport(string key) => _reported.Add(key);
    }
}
