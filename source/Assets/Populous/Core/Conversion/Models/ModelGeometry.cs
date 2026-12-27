using System;
using System.Collections.Generic;
using Populous.Data.Appearance;
using Populous.Formats.Models;

namespace Populous.Conversion.Models
{
    /// <summary>
    /// One object of a bank turned into plain triangle lists, in cells (one Unity unit per cell side) and in uv of the world
    /// model atlas (512 × 1,024, v up): the BL320 page on the left, tile t at pixel ((t % 8) · 32, (t / 8) · 32) from the top,
    /// and the flat palette colours on the right, index i in the 16 × 16 block at column i % 16, row i / 16 from the top. A
    /// point of value v is v · scale / 65,536 cells on every axis (render space is 256 units per cell and v · scale / 256
    /// units). Quads become (0, 1, 2) and (0, 2, 3), in the stored order (the game culls back faces and stores a reversed copy
    /// where both sides show); faces that are never drawn are left out. Each face has its own corners (tiles differ per face).
    /// Faces on tile 92 point into frame 0 of the flame frames (from <see cref="FlameLeft"/>, <see cref="FlameTop"/>); mode
    /// 0x20 faces are marked blended.
    /// </summary>
    public sealed class ModelGeometry
    {
        /// <summary>Atlas width in pixels.</summary>
        public const int AtlasWidth = 512;

        /// <summary>Atlas height in pixels.</summary>
        public const int AtlasHeight = 1024;

        /// <summary>Side of a tile in pixels.</summary>
        public const int TileSize = 32;

        /// <summary>Tiles per row of the page.</summary>
        public const int TilesPerRow = 8;

        /// <summary>Side of a flat colour block in pixels.</summary>
        public const int ColourBlock = 16;

        /// <summary>Left edge of the flat colours in pixels.</summary>
        public const int ColoursLeft = 256;

        /// <summary>Left edge of the flame frames (the right half, under the sprites; frame f at column f % 8, row f / 8).</summary>
        public const int FlameLeft = 256;

        /// <summary>Top edge of the flame frames in pixels.</summary>
        public const int FlameTop = 512;

        /// <summary>Flame frames per row.</summary>
        public const int FlameColumns = 8;

        /// <summary>Left edge of the new building styles' roof tiles (tile <see cref="BuildingStyleModels.FirstStyleTile"/> + s at column s % 8, row s / 8).</summary>
        public const int StyleTilesLeft = 256;

        /// <summary>Top edge of the style tiles: the first free row under the highlight tiles.</summary>
        public const int StyleTilesTop = WorldModelAtlas.HighlightTop
            + (((WorldModelAtlas.HighlightSlots + WorldModelAtlas.HighlightColumns - 1) / WorldModelAtlas.HighlightColumns) * TileSize);

        private ModelGeometry(float[] positions, float[] uvs, float[] keyed, float[] blended, float[] animated, float[] ghost, int[] triangles,
            float[] stageMasks, float[] corners, float[] sortBiases)
        {
            StageMasks = stageMasks;
            SortBiases = sortBiases;
            Corners = corners;
            Positions = positions;
            Uvs = uvs;
            Keyed = keyed;
            Blended = blended;
            Animated = animated;
            Ghost = ghost;
            Triangles = triangles;
        }

        /// <summary>x, y, z per vertex, in cells.</summary>
        public float[] Positions { get; }

        /// <summary>u, v per vertex.</summary>
        public float[] Uvs { get; }

        /// <summary>Per vertex: 1 when its face does not draw texel 0 (modes 4 and 7), else 0.</summary>
        public float[] Keyed { get; }

        /// <summary>Per vertex: 1 when its face is blended over the screen (mode 0x20), else 0.</summary>
        public float[] Blended { get; }

        /// <summary>
        /// Per vertex: 1 when its face shows the thing's flame frame (tile 92): its uv is in frame 0 of the flame frames,
        /// and the shader moves it to the current frame.
        /// </summary>
        public float[] Animated { get; }

        /// <summary>Per vertex: 1 when its face is a ghost face (modes 0x13 … 0x16), drawn translucent over the screen, else 0.</summary>
        public float[] Ghost { get; }

        /// <summary>Per vertex: its face's depth bias in buckets of 1/16 cell (signed; PaintedMesh).</summary>
        public float[] SortBiases { get; }

        /// <summary>Per vertex: its face's construction stage bits.</summary>
        public float[] StageMasks { get; }

        /// <summary>
        /// Per vertex: its corner in its face (0 … 3) + 4 when the face is a quad; the shader draws a face of a stage being
        /// built as its edges from it (plan F9.12, the original's wooden frame).
        /// </summary>
        public float[] Corners { get; }

        /// <summary>Three vertex indices per triangle.</summary>
        public int[] Triangles { get; }

        /// <summary>Vertices.</summary>
        public int VertexCount => Positions.Length / 3;

        /// <summary>
        /// The geometry of object <paramref name="number"/> for owner layer <paramref name="tribeLayer"/> (0 … 3): faces on a
        /// tribe tile take tile + layer when the object allows it. With <paramref name="flameFrames"/> the blended faces on
        /// tile 92 point into frame 0 of the atlas's flame frames; without (no animation table) they keep their page tile. With
        /// <paramref name="points"/> ≥ 0 the corners sit at that object's points instead (a keyframe of an animated object: same
        /// faces and vertex order, the keyframe's shape; it must have as many points).
        /// </summary>
        public static ModelGeometry Build(OriginalModelBank bank, int number, int tribeLayer, bool flameFrames = true, int points = -1)
        {
            if (bank == null)
            {
                throw new ArgumentNullException(nameof(bank));
            }

            if (tribeLayer < 0 || tribeLayer > 3)
            {
                throw new ArgumentOutOfRangeException(nameof(tribeLayer), tribeLayer, "tribe layers are 0 … 3");
            }

            OriginalModel item = bank[number];
            OriginalModel shape = points >= 0 ? bank[points] : item;
            if (shape.PointCount != item.PointCount)
            {
                throw new ArgumentException("object " + points + " has " + shape.PointCount + " points, object " + number + " " + item.PointCount);
            }

            bool tribeTiles = item.HasTribeTiles || OriginalTileFlags.IsForcedTribeObject(bank.Bank, number);
            float scale = item.Scale / 65536f;
            var positions = new List<float>();
            var uvs = new List<float>();
            var keyed = new List<float>();
            var blended = new List<float>();
            var animated = new List<float>();
            var ghost = new List<float>();
            var stages = new List<float>();
            var biases = new List<float>();
            var corners = new List<float>();
            var triangles = new List<int>();
            for (int f = 0; f < item.FaceCount; f++)
            {
                OriginalModelFace face = bank.FaceOf(in item, f);
                if (!face.IsDrawn)
                {
                    continue;
                }

                int first = positions.Count / 3;
                int tile = face.Tile;
                if (face.IsTextured && tribeTiles && OriginalTileFlags.IsTribeTile(tile))
                {
                    tile += tribeLayer;
                }

                // A face whose corners all share one uv draws that single texel (the boat's sail and keel, tile 186 at
                // 0, 0). Its uv sits on a texel corner, where point sampling picks any of four neighbours per pixel and
                // the face flickers; aim at the texel's centre instead.
                float centre = face.IsTextured && SingleTexel(face) ? 0.5f : 0f;
                for (int c = 0; c < face.CornerCount; c++)
                {
                    OriginalModelPoint point = bank.PointOf(in shape, face.PointAt(c));
                    positions.Add(point.X * scale);
                    positions.Add(point.Y * scale);
                    positions.Add(point.Z * scale);
                    float px;
                    float py;
                    bool flame = flameFrames && face.IsBlended && face.IsTextured && OriginalTileFlags.IsPerThingAnimated(face.Tile);
                    if (flame)
                    {
                        px = FlameLeft + (face.UAt(c) / 65536f);
                        py = FlameTop + (face.VAt(c) / 65536f);
                    }
                    else if (face.IsTextured && tile >= BuildingStyleModels.FirstStyleTile)
                    {
                        int slot = tile - BuildingStyleModels.FirstStyleTile;
                        px = StyleTilesLeft + ((slot % TilesPerRow) * TileSize) + (face.UAt(c) / 65536f) + centre;
                        py = StyleTilesTop + ((slot / TilesPerRow) * TileSize) + (face.VAt(c) / 65536f) + centre;
                    }
                    else if (face.IsTextured)
                    {
                        px = ((tile % TilesPerRow) * TileSize) + (face.UAt(c) / 65536f) + centre;
                        py = ((tile / TilesPerRow) * TileSize) + (face.VAt(c) / 65536f) + centre;
                    }
                    else
                    {
                        int colour = face.Tile & 0xFF;
                        px = ColoursLeft + ((colour % 16) * ColourBlock) + (ColourBlock / 2f);
                        py = ((colour / 16) * ColourBlock) + (ColourBlock / 2f);
                    }

                    uvs.Add(px / AtlasWidth);
                    uvs.Add(1f - (py / AtlasHeight));
                    keyed.Add(face.IsTextured && face.KeysIndexZero ? 1f : 0f);
                    blended.Add(face.IsBlended ? 1f : 0f);
                    animated.Add(flame ? 1f : 0f);
                    ghost.Add(face.IsTranslucent && !face.IsBlended ? 1f : 0f);
                    stages.Add(face.StageMask);
                    biases.Add(face.SortBias);
                    corners.Add(c + (face.CornerCount == 4 ? 4 : 0));
                }

                triangles.Add(first);
                triangles.Add(first + 1);
                triangles.Add(first + 2);
                if (face.CornerCount == 4)
                {
                    triangles.Add(first);
                    triangles.Add(first + 2);
                    triangles.Add(first + 3);
                }
            }

            return new ModelGeometry(positions.ToArray(), uvs.ToArray(), keyed.ToArray(), blended.ToArray(), animated.ToArray(), ghost.ToArray(), triangles.ToArray(),
                stages.ToArray(), corners.ToArray(), biases.ToArray());
        }

        private static bool SingleTexel(OriginalModelFace face)
        {
            for (int c = 1; c < face.CornerCount; c++)
            {
                if (face.UAt(c) != face.UAt(0) || face.VAt(c) != face.VAt(0))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>True when the object draws differently per owner (it has a face on a tribe tile it may shift).</summary>
        public static bool HasTribeFaces(OriginalModelBank bank, int number)
        {
            OriginalModel item = bank[number];
            if (item.IsEmpty || !(item.HasTribeTiles || OriginalTileFlags.IsForcedTribeObject(bank.Bank, number)))
            {
                return false;
            }

            for (int f = 0; f < item.FaceCount; f++)
            {
                OriginalModelFace face = bank.FaceOf(in item, f);
                if (face.IsTextured && OriginalTileFlags.IsTribeTile(face.Tile))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
