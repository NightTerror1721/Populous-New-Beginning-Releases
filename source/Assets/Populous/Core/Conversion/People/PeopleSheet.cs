namespace Populous.Conversion.People
{
    /// <summary>One converted sheet of people and its shade mask, with their paths relative to the content root.</summary>
    public sealed class PeopleSheet
    {
        internal PeopleSheet(string path, ImageData image, string maskPath, ImageData mask)
        {
            Path = path;
            Image = image;
            MaskPath = maskPath;
            Mask = mask;
        }

        /// <summary>The key <c>people.json</c> names it by ("Art/People/brave/stand.png").</summary>
        public string Path { get; }

        /// <summary>The colours.</summary>
        public ImageData Image { get; }

        /// <summary>The mask's key, or null when no tribe recolours the sheet.</summary>
        public string MaskPath { get; }

        /// <summary>The shade mask, or null.</summary>
        public ImageData Mask { get; }
    }
}
