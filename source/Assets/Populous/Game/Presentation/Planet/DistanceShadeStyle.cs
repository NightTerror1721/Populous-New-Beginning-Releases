using System;
using UnityEngine;

namespace Populous.Presentation.Planet
{
    /// <summary>
    /// How the view lights the 3D models and darkens them, and the terrain, with camera depth. Depths are in cells from the
    /// pivot along the view (negative nearer the camera). A model face's light level is the original's object light, ambient +
    /// intensity · max(0, n · sun) (28 … 43 by default; 32 is neutral and light above it adds white), and loses one level per
    /// <see cref="CellsPerLevel"/> past <see cref="StartCells"/>, never under <see cref="MinLevel"/>: near faces keep their
    /// light, far ones go almost black. People are not darkened (the original's sprites carry no light).
    /// </summary>
    [Serializable]
    public sealed class DistanceShadeStyle
    {
        /// <summary>Depth where the models start losing light, cells (the 1.5's −4,096 units; the original −3,328).</summary>
        public float StartCells = -16f;

        /// <summary>Cells of depth per light level lost (the 1.5's 256 units); 0 turns the darkening off.</summary>
        [Min(0f)]
        public float CellsPerLevel = 1f;

        /// <summary>The darkest light level (the 1.5's 1).</summary>
        [Min(0f)]
        public float MinLevel = 1f;

        /// <summary>A model face's light with its back to the sun (the original's object light ambient, 28).</summary>
        public float FaceAmbient = 28f;

        /// <summary>Light a face gains facing the sun fully (the original's object light intensity, 15).</summary>
        public float FaceSunIntensity = 15f;

        /// <summary>Direction towards the sun, world axes (the original's (147, 147, 147): up and along +x, +z).</summary>
        public Vector3 SunDirection = new Vector3(1f, 1f, 1f);

        /// <summary>
        /// Whether the land darkens too, from <see cref="TerrainStartCells"/> (Krampus's 1.5 captures show it; the 1.5's own
        /// land rule, has its parameters at 0).
        /// </summary>
        public bool Terrain = true;

        /// <summary>Depth where the land starts losing light, cells (from Krampus's captures: at the pivot) [P].</summary>
        public float TerrainStartCells = 0f;

        /// <summary>Depth where the sea's crests start to brighten, cells.</summary>
        public float SeaStartCells = -20f;

        /// <summary>Crest gain per cell² past <see cref="SeaStartCells"/>; 0 leaves the crests as they are.</summary>
        [Min(0f)]
        public float SeaGain = 0.0025f;
    }
}
