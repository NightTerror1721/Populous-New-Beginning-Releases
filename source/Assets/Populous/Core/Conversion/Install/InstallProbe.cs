using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Populous.Conversion.Audio;
using Populous.Conversion.FrontEnd;
using Populous.Conversion.Levels;
using Populous.Conversion.Sprites;
using Populous.Formats.Binary;
using Populous.Formats.Graphics;
using Populous.Formats.Levels;

namespace Populous.Conversion.Install
{
    /// <summary>Tells whether a folder is a copy of the original the import can use (plan F18.5.4), without making anything of it.</summary>
    public static class InstallProbe
    {
        private const string Executable = "popTB.exe";
        private const string Constants = "levels/constant.dat";
        private const string People = SpriteImages.DataFolder + "HSPR0-0.DAT";
        private const string ModernPeople = SpriteImages.DataFolder + "HSPR1-0.DAT";

        // Any of them says that a folder is, or was, a copy.
        private static readonly string[] Marks = { Executable, People, Constants };

        /// <summary>The files without which the import stops: every other one has a stand-in or is optional.</summary>
        public static IReadOnlyList<string> Required { get; } = ListRequired();

        /// <summary>Looks at a folder.</summary>
        public static InstallReport Check(IOriginalFiles files)
        {
            if (files == null)
            {
                throw new ArgumentNullException(nameof(files));
            }

            string reading = null;
            try
            {
                if (!Array.Exists(Marks, files.Exists))
                {
                    return NotPopulous();
                }

                reading = People;
                string edition = EditionOf(files);
                bool patched = files.Exists(ModernPeople);
                var missing = new List<string>();
                foreach (string file in Required)
                {
                    if (!files.Exists(file))
                    {
                        missing.Add(file);
                    }
                }

                if (missing.Count > 0)
                {
                    return new InstallReport(InstallState.Incomplete, edition, patched, missing);
                }

                reading = SpriteImages.PaletteFile;
                SpriteImages.ReadPalette(files);
                reading = People;
                if (!StartsWith(files.Read(People), SpriteBankReader.Magic))
                {
                    return Unreadable(People);
                }

                return new InstallReport(InstallState.Complete, edition, patched, missing);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is OriginalFormatException)
            {
                // Before it is known to be a copy, a folder that cannot be opened is just another folder.
                return reading != null ? Unreadable(reading) : NotPopulous();
            }
        }

        private static InstallReport NotPopulous() => new InstallReport(InstallState.NotPopulous, "other", false, Array.Empty<string>());

        private static InstallReport Unreadable(string file)
        {
            string[] files = { file };
            return new InstallReport(InstallState.Unreadable, "other", false, files);
        }

        private static bool StartsWith(byte[] file, string magic)
        {
            if (file.Length < magic.Length)
            {
                return false;
            }

            for (int i = 0; i < magic.Length; i++)
            {
                if (file[i] != magic[i])
                {
                    return false;
                }
            }

            return true;
        }

        // By what each shop's client leaves next to the game.
        private static string EditionOf(IOriginalFiles files)
        {
            foreach (string file in files.List(string.Empty))
            {
                if (file.StartsWith("goggame-", StringComparison.OrdinalIgnoreCase))
                {
                    return "gog";
                }

                if (file.Equals("installScript.vdf", StringComparison.OrdinalIgnoreCase))
                {
                    return "steam";
                }
            }

            return files.List(".egstore").Count > 0 ? "epic" : "other";
        }

        private static IReadOnlyList<string> ListRequired()
        {
            const string Data = SpriteImages.DataFolder;
            var files = new List<string>
            {
                Executable, Constants, SpriteImages.PaletteFile, People, Data + "VSTART-0.ANI", Data + "VFRA-0.ANI", Data + "VELE-0.ANI",
                Data + HudSprites.HfxBank, Data + SpellUiSprites.PointerBank, Data + PointerSprites.DigitBank, Data + WorldFileNames.WaterNoise,
                "objects/OBJS0-2.DAT", "objects/FACS0-2.DAT", "objects/PNTS0-2.DAT", "language/lang00.dat",
                AudioConverter.Folder + "/Soundd2.sdt", AudioConverter.Folder + "/POPfightnew.sdt", FrontEndFiles.Folder + FrontEndFiles.MainPalette,
            };
            foreach (string font in FrontEndFontConverter.RequiredFiles)
            {
                files.Add(FrontEndFiles.Folder + font);
            }

            for (byte landscape = 0; landscape < LandscapeCode.Count; landscape++)
            {
                var names = new WorldFileNames(landscape);
                foreach (string file in new[] { names.Palette, names.HeightColours, names.SlopeColours, names.Noise, names.Sky, names.Fade })
                {
                    files.Add(Data + file);
                }
            }

            for (int level = 1; level <= LevelConverter.CampaignLevels; level++)
            {
                string stem = "levels/levl2" + level.ToString("D3", CultureInfo.InvariantCulture);
                files.Add(stem + ".dat");
                files.Add(stem + ".hdr");
            }

            return files;
        }
    }
}
