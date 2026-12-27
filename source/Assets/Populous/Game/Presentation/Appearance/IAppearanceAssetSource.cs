using UnityEngine;

namespace Populous.Presentation.Appearance
{
    /// <summary>
    /// Turns the paths of the appearance manifests into Unity objects. The base game uses the table the editor generates
    /// (<see cref="BuiltInAppearanceAssets"/>); mods (F19.3) will read files from disk with another implementation.
    /// </summary>
    public interface IAppearanceAssetSource
    {
        /// <summary>
        /// The cells of a sheet, row-major from the top row: 8 rows (directions) of columns (frames). The pivot is in pixels
        /// from the cell's top-left. Called at load only; the sprites are kept by the catalogs.
        /// </summary>
        bool TryGetSheet(string path, int cellWidth, int cellHeight, int pivotX, int pivotY, out Sprite[] cells);

        /// <summary>A mesh by path (models, F5.8).</summary>
        bool TryGetMesh(string path, out Mesh mesh);

        /// <summary>A texture by path.</summary>
        bool TryGetTexture(string path, out Texture2D texture);
    }
}
