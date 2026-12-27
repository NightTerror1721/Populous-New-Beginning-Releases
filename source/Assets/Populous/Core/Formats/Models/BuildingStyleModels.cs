using System;
using System.Collections.Generic;

namespace Populous.Formats.Models
{
    /// <summary>
    /// The models of the new building styles 5-8 (owner layers 4-7): an object bank in the original's formats
    /// (<see cref="ModelBankReader"/>) whose object i is record <see cref="OriginalBuildingModels.StyleRecordBase"/> + i of
    /// the campaign's banks (<see cref="OriginalBuildingModels.StyleRecord"/>). Made from bank 2 by Tools/BuildingStyles:
    /// each building's records keep the faces of the original layer they come from with new points (roof tiles 24-27
    /// become <see cref="FirstStyleTile"/> + style − 5, the style's own roof tile), the spy huts are models of their own.
    /// Their tiles are those of layer 0 and the tribe flag is clear: the shade mask colours them per owner. Pure.
    /// </summary>
    public static class BuildingStyleModels
    {
        /// <summary>Tile of style 5's roof; styles 6-8 follow (tiles past the BL320 page, drawn from the atlas's style tiles).</summary>
        public const int FirstStyleTile = 256;

        /// <summary>Roof tiles of the new styles.</summary>
        public const int StyleTiles = 4;

        /// <summary>
        /// <paramref name="bank"/> with the style records appended from record <see cref="OriginalBuildingModels.StyleRecordBase"/>
        /// (empty records fill the gap); the bank itself when it does not hold the campaign's buildings (a style record's faces
        /// must match the original record it comes from) or already reaches the style records.
        /// </summary>
        public static OriginalModelBank Extend(OriginalModelBank bank, OriginalModelBank styles)
        {
            if (bank == null)
            {
                throw new ArgumentNullException(nameof(bank));
            }

            if (styles == null || bank.Count > OriginalBuildingModels.StyleRecordBase || !Matches(bank, styles))
            {
                return bank;
            }

            var objects = new List<OriginalModel>(OriginalBuildingModels.StyleRecordBase + styles.Count);
            for (int i = 0; i < bank.Count; i++)
            {
                objects.Add(bank[i]);
            }

            while (objects.Count < OriginalBuildingModels.StyleRecordBase)
            {
                objects.Add(default);
            }

            var faces = new List<OriginalModelFace>(bank.FaceTotal + styles.FaceTotal);
            var points = new List<OriginalModelPoint>(bank.PointTotal + styles.PointTotal);
            for (int i = 0; i < bank.FaceTotal; i++)
            {
                faces.Add(bank.FaceAt(i));
            }

            for (int i = 0; i < bank.PointTotal; i++)
            {
                points.Add(bank.PointAt(i));
            }

            for (int i = 0; i < styles.Count; i++)
            {
                OriginalModel item = styles[i];
                objects.Add(item.IsEmpty
                    ? default
                    : new OriginalModel(item.Flags, item.FirstFace + bank.FaceTotal, item.FaceCount, item.FirstPoint + bank.PointTotal,
                        item.PointCount, item.Scale, item.MinX, item.MinZ, item.OffsetX, item.OffsetZ, item.Shapes));
            }

            for (int i = 0; i < styles.FaceTotal; i++)
            {
                faces.Add(styles.FaceAt(i));
            }

            for (int i = 0; i < styles.PointTotal; i++)
            {
                points.Add(styles.PointAt(i));
            }

            return new OriginalModelBank(bank.Bank, objects, faces, points);
        }

        /// <summary>
        /// True when every style record of <paramref name="styles"/> made from an original record (all but
        /// <see cref="OriginalBuildingModels.RedesignedDefinition"/>'s) has as many faces as that building's layer-3 record of
        /// <paramref name="bank"/>, and at least one does.
        /// </summary>
        public static bool Matches(OriginalModelBank bank, OriginalModelBank styles)
        {
            int checkedRecords = 0;
            foreach ((string id, int record, OriginalBuildingModels.Rule rule) in OriginalBuildingModels.Rows)
            {
                if (rule == OriginalBuildingModels.Rule.Shared || id == OriginalBuildingModels.RedesignedDefinition)
                {
                    continue;
                }

                int looks = rule == OriginalBuildingModels.Rule.Hut ? OriginalBuildingModels.HutBases.Length : 1;
                for (int look = 0; look < looks; look++)
                {
                    int original = OriginalBuildingModels.RecordOf(record, rule, look, OriginalBuildingModels.OriginalLayers - 1);
                    for (int layer = OriginalBuildingModels.OriginalLayers; layer < OriginalBuildingModels.OwnerLayers; layer++)
                    {
                        int style = OriginalBuildingModels.RecordOf(record, rule, look, layer) - OriginalBuildingModels.StyleRecordBase;
                        if (style < 0 || style >= styles.Count || styles[style].IsEmpty)
                        {
                            continue;
                        }

                        if (original >= bank.Count || bank[original].FaceCount != styles[style].FaceCount)
                        {
                            return false;
                        }

                        checkedRecords++;
                    }
                }
            }

            return checkedRecords > 0;
        }
    }
}
