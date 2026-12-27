using System.IO;
using Populous.Formats.Models;

namespace Populous.Editor.Models
{
    /// <summary>
    /// The new building styles' records (<see cref="BuildingStyleModels"/>): the bank in <see cref="Folder"/>, made by
    /// <c>BuildingStyleConverter</c>, appended to the original banks that hold the campaign's buildings.
    /// </summary>
    internal static class BuildingStyleBank
    {
        /// <summary>Folder of the style bank's OBJS, FACS and PNTS files.</summary>
        public const string Folder = "Assets/Populous/Editor/Models/BuildingStyles";

        /// <summary>The style bank, or null when its files are missing.</summary>
        public static OriginalModelBank Read()
        {
            string objs = Path.Combine(Folder, "OBJS.bytes");
            string facs = Path.Combine(Folder, "FACS.bytes");
            string pnts = Path.Combine(Folder, "PNTS.bytes");
            if (!File.Exists(objs) || !File.Exists(facs) || !File.Exists(pnts))
            {
                return null;
            }

            return ModelBankReader.Read(-1, File.ReadAllBytes(objs), File.ReadAllBytes(facs), File.ReadAllBytes(pnts), "building styles");
        }
    }
}
