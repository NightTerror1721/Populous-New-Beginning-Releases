using System;
using System.Collections.Generic;
using System.Globalization;
using Populous.Data.Definitions;
using Populous.Data.Levels;
using Populous.Formats.Constants;
using Populous.Formats.Import;
using Populous.Formats.Models;

namespace Populous.Conversion.Levels
{
    /// <summary>
    /// The original's rules and levels in our formats: the definitions from <c>levels/constant.dat</c>, the 25 campaign levels
    /// and the multiplayer ones from <c>levels/levl2NNN.*</c>.
    /// </summary>
    public sealed class LevelConverter
    {
        /// <summary>Levels of the campaign (<c>levels/complete.txt</c> lists 1 … 25).</summary>
        public const int CampaignLevels = 25;

        /// <summary>The tutorial's file number (levl2079, named "TUTORIAL" in its header): not a skirmish map.</summary>
        public const int TutorialLevel = 79;

        private const string Folder = "levels";

        private readonly IOriginalFiles _files;
        private readonly OriginalModelBank _styles;

        /// <summary>A converter over <paramref name="files"/>; <paramref name="styles"/>: the bank of building styles 5 … 8, or null for none.</summary>
        public LevelConverter(IOriginalFiles files, OriginalModelBank styles)
        {
            _files = files ?? throw new ArgumentNullException(nameof(files));
            _styles = styles;
        }

        /// <summary>Our id of campaign level <paramref name="number"/> (1 → "campaign-01").</summary>
        public static string CampaignId(int number) => "campaign-" + number.ToString("D2", CultureInfo.InvariantCulture);

        /// <summary>Our id of multiplayer level <paramref name="number"/> (file levl2080 → 80 → "multiplayer-080").</summary>
        public static string MultiplayerId(int number) => "multiplayer-" + number.ToString("D3", CultureInfo.InvariantCulture);

        /// <summary>
        /// The multiplayer / skirmish levels of the copy: every <c>levl2NNN.dat</c> past the campaign (NNN &gt; 25) but the
        /// tutorial, ascending. The original numbers are sparse (80, 82 …).
        /// </summary>
        public IReadOnlyList<int> FindMultiplayer()
        {
            var numbers = new List<int>();
            foreach (string path in _files.List(Folder))
            {
                string name = path.Substring(Folder.Length + 1).ToLowerInvariant();
                if (name.Length == 12 && name.StartsWith("levl2", StringComparison.Ordinal) && name.EndsWith(".dat", StringComparison.Ordinal)
                    && int.TryParse(name.Substring(5, 3), NumberStyles.None, CultureInfo.InvariantCulture, out int n)
                    && n > CampaignLevels && n != TutorialLevel)
                {
                    numbers.Add(n);
                }
            }

            numbers.Sort();
            return numbers;
        }

        /// <summary>
        /// The definitions, from <c>constant.dat</c>, <c>objects/SHAPES.DAT</c> (footprints; one cell each when missing),
        /// <c>data/smoke.txt</c> (the non-blue models' attach point offsets) and the campaign's object bank (debris faces).
        /// </summary>
        /// <exception cref="OriginalFileMissingException"><c>constant.dat</c> is missing.</exception>
        /// <exception cref="Populous.Formats.Binary.OriginalFormatException">A file is damaged.</exception>
        public GameDefinitions ReadDefinitions(ImportReport report)
        {
            OriginalConstantSet constants = ConstantsReader.Read(_files.Read(Folder + "/constant.dat"), "constant.dat");
            byte[] shapes = _files.ReadOrNull("objects/SHAPES.DAT");
            const string SmokePath = "data/smoke.txt";
            Dictionary<int, int[]> smoke = null;
            if (_files.Exists(SmokePath))
            {
                smoke = SmokeOffsetsReader.Read(_files.ReadText(SmokePath), "smoke.txt");
            }
            else
            {
                report.Warn("data/smoke.txt not found: the non-blue huts and towers smoke and seat from the blue model's points");
            }

            return DefinitionsImporter.Import(constants, report, shapes != null ? ShapesReader.Read(shapes, "shapes.dat") : null, ReadBuildingBank(report), smoke);
        }

        /// <summary>Campaign level <paramref name="number"/> (1 … <see cref="CampaignLevels"/>).</summary>
        /// <exception cref="OriginalFileMissingException">Its <c>.dat</c> or <c>.hdr</c> is missing.</exception>
        /// <exception cref="Populous.Formats.Binary.OriginalFormatException">A file is damaged.</exception>
        public LevelDefinition ReadCampaign(int number, GameDefinitions definitions, ImportReport report) =>
            ReadLevel(CampaignId(number), number, definitions, report);

        /// <summary>
        /// Multiplayer level <paramref name="number"/> with its own header's spells and buildings: the original gives every
        /// player the header's masks.
        /// </summary>
        /// <exception cref="OriginalFileMissingException">Its <c>.dat</c> or <c>.hdr</c> is missing.</exception>
        /// <exception cref="Populous.Formats.Binary.OriginalFormatException">A file is damaged.</exception>
        public LevelDefinition ReadMultiplayer(int number, GameDefinitions definitions, ImportReport report) =>
            ReadLevel(MultiplayerId(number), number, definitions, report);

        private LevelDefinition ReadLevel(string id, int number, GameDefinitions definitions, ImportReport report)
        {
            string stem = "levl2" + number.ToString("D3", CultureInfo.InvariantCulture);
            string path = Folder + "/" + stem;
            var importer = new LevelImporter(ObjectTranslationTable.CreateDefault(), definitions);

            // Six campaign levels ship without a .inf.
            return importer.Import(id, _files.Read(path + ".dat"), _files.Read(path + ".hdr"), _files.ReadOrNull(path + ".ver") ?? Array.Empty<byte>(),
                _files.ReadOrNull(path + ".inf") ?? Array.Empty<byte>(), stem, report);
        }

        // The campaign's object bank (OBJS/FACS/PNTS 0-2) for the buildings' debris faces; none when its files are missing (reported).
        private OriginalModelBank ReadBuildingBank(ImportReport report)
        {
            string number = BuildingFacesImporter.CampaignBank.ToString(CultureInfo.InvariantCulture);
            byte[] objs = _files.ReadOrNull("objects/OBJS0-" + number + ".DAT");
            byte[] facs = _files.ReadOrNull("objects/FACS0-" + number + ".DAT");
            byte[] pnts = _files.ReadOrNull("objects/PNTS0-" + number + ".DAT");
            if (objs == null || facs == null || pnts == null)
            {
                report.Warn("object bank " + number + " not found: the buildings get no debris faces");
                return null;
            }

            OriginalModelBank bank = ModelBankReader.Read(BuildingFacesImporter.CampaignBank, objs, facs, pnts, "bank " + number);
            return _styles == null ? bank : BuildingStyleModels.Extend(bank, _styles);
        }
    }
}
