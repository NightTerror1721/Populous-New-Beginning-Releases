namespace Populous.Conversion.Models
{
    /// <summary>One converted world atlas and its shade mask, with their paths relative to the content root.</summary>
    public sealed class ModelAtlas
    {
        internal ModelAtlas(string path, ImageData image, string maskPath, ImageData mask)
        {
            Path = path;
            Image = image;
            MaskPath = maskPath;
            Mask = mask;
        }

        /// <summary>The key <c>models.json</c> names it by ("Art/Models/Atlases/C-0.png").</summary>
        public string Path { get; }

        /// <summary>The colours.</summary>
        public ImageData Image { get; }

        /// <summary>The mask's key.</summary>
        public string MaskPath { get; }

        /// <summary>The shade mask.</summary>
        public ImageData Mask { get; }
    }
}
