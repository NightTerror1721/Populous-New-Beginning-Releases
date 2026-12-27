using System;
using System.Collections.Generic;
using System.IO;
using Populous.Conversion;
using Populous.Editor.Import;
using Populous.Formats.Graphics;
using Populous.Formats.Import;
using Populous.Presentation.Cameras;
using UnityEditor;
using UnityEngine;

namespace Populous.Editor.Graphics
{
    /// <summary>
    /// Turns the 1.5 patch's <c>VCONFIG1.DAT</c> into a <see cref="ViewPresetTable"/>: one mode per screen size with its
    /// presets 0 (normal), 2 and 3 (zoom ends). A preset with 0 view cells takes its drawn width from the mode's gamut points,
    /// as the patch does (<c>⌈2 · farthest point⌉ + 2</c>, at most 260), so the disc reaches the farthest gamut point; F3.22
    /// then widens it to the horizon.
    /// </summary>
    internal static class ViewPresetImporter
    {
        /// <summary>Project path of the table.</summary>
        public const string TablePath = ContentPaths.SourceRoot + "/Camera/ViewPresets.asset";

        private const string FileName = "VCONFIG1.DAT";
        private const int MaxCells = 260;

        [MenuItem("Populous/Camera/Import view presets by screen size (VCONFIG1)")]
        private static void ImportMenu()
        {
            string install = OriginalInstallSettings.Path;
            if (!OriginalInstallSettings.IsValid(install))
            {
                Debug.LogError("No original install at \"" + install + "\". Set the original install folder first.");
                return;
            }

            ViewPresetTable table = Import(install);
            Debug.Log("Imported " + table.Modes.Length + " view modes into " + TablePath + ".");
        }

        /// <summary>Reads <c>data/VCONFIG1.DAT</c> of the install and writes the table asset.</summary>
        public static ViewPresetTable Import(string installRoot)
        {
            byte[] file = new OriginalFolder(installRoot).Read("data/" + FileName); // only the 1.5 has it
            ViewPresetMode[] modes = Convert(ViewConfigReader.Read(file, FileName));
            var table = AssetDatabase.LoadAssetAtPath<ViewPresetTable>(TablePath);
            if (table == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(TablePath));
                table = ScriptableObject.CreateInstance<ViewPresetTable>();
                AssetDatabase.CreateAsset(table, TablePath);
            }

            table.SetModes(modes);
            EditorUtility.SetDirty(table);
            AssetDatabase.SaveAssets();
            return table;
        }

        /// <summary>The non-empty modes as presets (pure: tests call it).</summary>
        public static ViewPresetMode[] Convert(OriginalViewMode[] modes)
        {
            var result = new List<ViewPresetMode>();
            foreach (OriginalViewMode mode in modes)
            {
                if (mode.ScreenWidth <= 0 || mode.ScreenHeight <= 0)
                {
                    continue;
                }

                int gamutCells = GamutCells(mode.Presets[0].Gamut);
                result.Add(new ViewPresetMode
                {
                    Width = mode.ScreenWidth,
                    Height = mode.ScreenHeight,
                    PivotBelowCentre = mode.Presets[0].PivotOffsetPixels,
                    Normal = Preset(mode.Presets[0], gamutCells),
                    ZoomPositive = Preset(mode.Presets[2], gamutCells),
                    ZoomNegative = Preset(mode.Presets[3], gamutCells),
                    SkyRowsNormal = Math.Max(0, (int)mode.Presets[0].SkyHorizonRow),
                    SkyRowsZoomPositive = Math.Max(0, (int)mode.Presets[2].SkyHorizonRow),
                    SkyRowsZoomNegative = Math.Max(0, (int)mode.Presets[3].SkyHorizonRow),
                });
            }

            return result.ToArray();
        }

        private static bool HasGamut(short[] gamut)
        {
            foreach (short value in gamut)
            {
                if (value != 0)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Cells across from the gamut points: ⌈2 · the farthest point's distance⌉ + 2, 2 … 260.</summary>
        public static int GamutCells(short[] gamut)
        {
            double farthest = 0d;
            for (int i = 0; i + 1 < gamut.Length; i += 2)
            {
                farthest = Math.Max(farthest, Math.Sqrt((gamut[i] * gamut[i]) + (gamut[i + 1] * gamut[i + 1])));
            }

            return Math.Min(MaxCells, Math.Max(2, (int)Math.Ceiling(2d * farthest) + 2));
        }

        // Each preset's own gamut when it has one (mode 11's zoomed-in preset is narrower than its normal one), else the
        // normal preset's.
        private static ViewPreset Preset(in OriginalViewPreset preset, int gamutCells) => new ViewPreset(
            preset.CurvatureK,
            preset.ViewCells > 0 ? preset.ViewCells : HasGamut(preset.Gamut) ? GamutCells(preset.Gamut) : gamutCells,
            // our view cells = disc diameter: radius = farthest point
            preset.ScaleY,
            preset.EyeDistance,
            preset.TiltSteps);
    }
}
