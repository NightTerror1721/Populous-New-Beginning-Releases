using Populous.Formats.Binary;
using Populous.Formats.Graphics;

namespace Populous.Conversion.FrontEnd
{
    /// <summary>The original's front-end files (<c>data/fenew</c>).</summary>
    public static class FrontEndFiles
    {
        /// <summary>Their folder.</summary>
        public const string Folder = "data/fenew/";

        /// <summary>The palette of the menus.</summary>
        public const string MainPalette = "fepal0.dat";

        /// <summary>The palette <paramref name="name"/> (256 × RGBX), or null when the copy lacks it.</summary>
        /// <exception cref="OriginalFormatException">It is too short.</exception>
        public static OriginalPalette Palette(IOriginalFiles files, string name) =>
            files.Exists(Folder + name) ? WorldGraphicsReader.ReadPalette(files.Read(Folder + name), name) : null;

        /// <summary>The sprite bank <paramref name="name"/>, or null when the copy lacks it.</summary>
        /// <exception cref="OriginalFormatException">It is damaged.</exception>
        public static OriginalSpriteBank Bank(IOriginalFiles files, string name) =>
            files.Exists(Folder + name) ? SpriteBankReader.Read(files.Read(Folder + name), name) : null;
    }
}
