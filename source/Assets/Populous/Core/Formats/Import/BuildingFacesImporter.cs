using System;
using Populous.Data.Definitions;
using Populous.Formats.Models;

namespace Populous.Formats.Import
{
    /// <summary>
    /// Plus the model's placement per heading quarter (<see cref="BuildingModelPlacement"/>). The campaign's banks 2 … 7 share
    /// their building geometry, so one bank serves every level. Pure.
    /// </summary>
    public static class BuildingFacesImporter
    {
        /// <summary>The bank the campaign's levels draw their buildings from (banks 2 … 7 hold the same geometry).</summary>
        public const int CampaignBank = 2;

        /// <summary>
        /// The face sets of building <paramref name="definition"/>: one (single record), one per owner layer or 3 per owner layer
        /// (hut looks × owners) — 8 layers when the bank holds the new styles' records (<see cref="BuildingStyleModels"/>), else
        /// the original's 4; null when the definition has no row or a record is missing (reported).
        /// </summary>
        public static BuildingFaceSet[] Import(string definition, OriginalModelBank bank, OriginalShape[] shapes, ImportReport report)
        {
            if (bank == null)
            {
                return null;
            }

            foreach ((string id, int record, OriginalBuildingModels.Rule rule) in OriginalBuildingModels.Rows)
            {
                if (id != definition)
                {
                    continue;
                }

                int looks = rule == OriginalBuildingModels.Rule.Hut ? OriginalBuildingModels.HutBases.Length : 1;
                int layers = rule == OriginalBuildingModels.Rule.Shared ? 1 : LayersIn(bank);
                var sets = new BuildingFaceSet[looks * layers];
                for (int look = 0; look < looks; look++)
                {
                    for (int layer = 0; layer < layers; layer++)
                    {
                        int number = OriginalBuildingModels.RecordOf(record, rule, look, layer);
                        if (number < 0 || number >= bank.Count || bank[number].IsEmpty)
                        {
                            report?.Warn("building " + definition + ": record " + number + " of bank " + bank.Bank + " is empty, no debris faces");
                            return null;
                        }

                        sets[(look * layers) + layer] = Of(bank, number, shapes);
                    }
                }

                return sets;
            }

            return null;
        }

        /// <summary>
        /// The top of building <paramref name="definition"/>'s models above their base: the highest point (p.y · scale >> 8) of
        /// any of its original records (the new styles' do not change the simulation's height); 0 when the bank or a row is
        /// missing.
        /// </summary>
        public static int Height(string definition, OriginalModelBank bank)
        {
            if (bank == null)
            {
                return 0;
            }

            int top = 0;
            foreach ((string id, int record, OriginalBuildingModels.Rule rule) in OriginalBuildingModels.Rows)
            {
                if (id != definition)
                {
                    continue;
                }

                int looks = rule == OriginalBuildingModels.Rule.Hut ? OriginalBuildingModels.HutBases.Length : 1;
                int layers = rule == OriginalBuildingModels.Rule.Shared ? 1 : OriginalBuildingModels.OriginalLayers;
                for (int look = 0; look < looks; look++)
                {
                    for (int layer = 0; layer < layers; layer++)
                    {
                        top = Math.Max(top, TopOf(bank, OriginalBuildingModels.RecordOf(record, rule, look, layer)));
                    }
                }
            }

            return top;
        }

        /// <summary>Owner layers of <paramref name="bank"/>'s per-owner buildings: 8 when it holds the new styles' records, else 4.</summary>
        public static int LayersIn(OriginalModelBank bank) =>
            bank != null && bank.Count > OriginalBuildingModels.StyleRecordBase ? OriginalBuildingModels.OwnerLayers : OriginalBuildingModels.OriginalLayers;

        /// <summary>The highest point of object <paramref name="number"/> (p.y · scale >> 8), 0 when missing or empty.</summary>
        public static int TopOf(OriginalModelBank bank, int number)
        {
            if (bank == null || number < 0 || number >= bank.Count || bank[number].IsEmpty)
            {
                return 0;
            }

            OriginalModel item = bank[number];
            int top = 0;
            for (int p = 0; p < item.PointCount; p++)
            {
                top = Math.Max(top, (bank.PointOf(in item, p).Y * item.Scale) >> 8);
            }

            return top;
        }

        /// <summary>The face set of object <paramref name="number"/> of <paramref name="bank"/>.</summary>
        public static BuildingFaceSet Of(OriginalModelBank bank, int number, OriginalShape[] shapes) => Of(bank, number, shapes, number);

        /// <summary>
        /// The face set of object <paramref name="number"/> of <paramref name="bank"/> at the points (and size) of object
        /// <paramref name="points"/>: an animated object's faces at a keyframe. The two must have as many points.
        /// </summary>
        /// <exception cref="ArgumentException">The objects have different point counts.</exception>
        public static BuildingFaceSet Of(OriginalModelBank bank, int number, OriginalShape[] shapes, int points)
        {
            if (bank == null)
            {
                throw new ArgumentNullException(nameof(bank));
            }

            OriginalModel item = bank[number];
            OriginalModel source = bank[points];
            if (source.PointCount != item.PointCount)
            {
                throw new ArgumentException("object " + points + " has " + source.PointCount + " points, object " + number + " " + item.PointCount);
            }

            var offsets = new int[8];
            if (!BuildingModelPlacement.TryOffsets(item, shapes, offsets))
            {
                Array.Clear(offsets, 0, offsets.Length);
            }

            var faces = new int[item.FaceCount * 4];
            for (int f = 0; f < item.FaceCount; f++)
            {
                OriginalModelFace face = bank.FaceOf(in item, f);
                int corners = face.CornerCount;
                int sx = 0, sy = 0, sz = 0;
                for (int c = 0; c < corners; c++)
                {
                    OriginalModelPoint point = bank.PointOf(in source, face.PointAt(c));
                    sx += (point.X * source.Scale) >> 8;
                    sy += (point.Y * source.Scale) >> 8;
                    sz += (point.Z * source.Scale) >> 8;
                }

                int hidden = face.IsDrawn ? 0 : BuildingFaceSet.Hidden;
                int quad = corners == 4 ? BuildingFaceSet.Quad : 0;
                int flags = (face.StageMask & 0xff) | hidden | quad;
                faces[f * 4] = flags;
                faces[(f * 4) + 1] = corners > 0 ? sx / corners : 0;
                faces[(f * 4) + 2] = corners > 0 ? sy / corners : 0;
                faces[(f * 4) + 3] = corners > 0 ? sz / corners : 0;
            }

            return new BuildingFaceSet(offsets, faces);
        }
    }
}
